from hashlib import sha256
from io import BytesIO
import json
import runpy
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import call, patch

import destructor_downloads as downloads
import receive


def package(payload=b"demo", extra=()):
    buffer = BytesIO()
    with tarfile.open(fileobj=buffer, mode="w:gz") as archive:
        for path, data in (("./Destructor.Api", payload), ("./appsettings.json", b"{}"), *extra):
            item = tarfile.TarInfo(path)
            item.mode = 0o600
            item.size = len(data)
            archive.addfile(item, BytesIO(data))
    return buffer.getvalue()


def release_set(entries):
    with BytesIO() as data:
        with tarfile.open(fileobj=data, mode="w") as archive:
            for name, content in entries:
                member = tarfile.TarInfo(name)
                member.size = len(content)
                archive.addfile(member, BytesIO(content))
        return data.getvalue()


def bundle(server, updates, windows=b"MZsetup"):
    return release_set([(receive.BUNDLE, server), (receive.ANDROID, b"apk"), (receive.WINDOWS, windows),
                        (receive.UPDATES, updates)])


class DeliveryTests(unittest.TestCase):
    secret = "demo-test+/=&%"
    first = "a" * 40 + "-123-1"
    second = "b" * 40 + "-234-1"

    @classmethod
    def setUpClass(cls):
        sign = runpy.run_path(str(Path(__file__).resolve().parents[1] / "scripts/sign-updates.py"))["sign"]
        with tempfile.TemporaryDirectory() as work:
            archive = Path(work) / "release.tar"
            key = Path(work) / "test.pub"
            archive.write_bytes(release_set([(receive.WINDOWS, b"MZsetup"), (receive.ANDROID, b"apk")]))
            sign(archive, "0.1.5.1", key)
            cls.key = key.read_bytes()
            with tarfile.open(archive, "r:") as signed:
                cls.updates = signed.extractfile(receive.UPDATES).read()

    def setUp(self):
        self.enterContext(patch("receive.service", side_effect=AssertionError("Unexpected systemd call")))
        self.enterContext(patch("receive.verify", side_effect=AssertionError("Unexpected HTTP request")))
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.base = Path(root.name)
        self.site = self.base / "site"
        (self.site / "public").mkdir(parents=True)
        (self.site / "update-key.pub").write_bytes(self.key)
        (self.site / "template.html").write_text(downloads.template(), encoding="utf-8")
        for folder in ("artifacts", "releases"):
            (self.base / folder).mkdir()

    def store(self, release):
        data = bundle(package(release.encode()), self.updates)
        receive.receive(f"store {release} {sha256(data).hexdigest()}", BytesIO(data), self.base, self.site)

    def activate(self, release):
        config = json.dumps({"clientId": "testclient", "clientSecret": self.secret}).encode()
        receive.receive(f"activate {release}", BytesIO(config), self.base, self.site)

    def test_delivery_keeps_the_build_separate_from_running_api_and_settings(self):
        self.store(self.first)
        folder = self.base / "artifacts" / self.first
        self.assertEqual({"SHA256SUMS", *receive.PACKAGES}, {p.name for p in folder.iterdir()})
        self.assertEqual(b"apk", (folder / receive.ANDROID).read_bytes())
        self.assertEqual(b"MZsetup", (folder / receive.WINDOWS).read_bytes())
        self.assertEqual(receive.checksums(folder), (folder / "SHA256SUMS").read_text())
        self.assertFalse((self.base / "current").exists())
        with self.assertRaises(ValueError):
            self.store(self.first)
        with patch("receive.service") as service, patch("receive.verify") as verify:
            self.activate(self.first)
            service.assert_called_once_with("restart")
            verify.assert_called_once_with(self.first)
        current = self.base / "current"
        self.assertEqual(self.first, (current / "Destructor.Api").read_text())
        self.assertEqual(0o750, (current / "Destructor.Api").stat().st_mode & 0o777)
        for name in ("appsettings.json", "appsettings.Production.json"):
            self.assertEqual(0o640, (current / name).stat().st_mode & 0o777)
        settings = json.loads((current / "appsettings.Production.json").read_text())
        self.assertEqual(self.first, settings["Deployment"]["Release"])
        self.assertEqual("testclient", settings["Yandex"]["ClientId"])
        self.assertEqual(self.secret, settings["Yandex"]["ClientSecret"])
        self.assertEqual(receive.checksums(folder), (folder / "SHA256SUMS").read_text())
        for file in folder.iterdir():
            self.assertNotIn(self.secret.encode(), file.read_bytes())

    def test_downloads_only_change_after_successful_activation(self):
        public = self.site / "public"
        link = public / "current"
        self.store(self.first)
        self.assertEqual([], list(public.iterdir()))
        with patch("receive.service"), patch("receive.verify"):
            self.activate(self.first)
            first = link.resolve(strict=True)
            self.store(self.second)
            self.assertEqual(first, link.resolve())
            self.assertIn("a" * 40, (link / "index.html").read_text())
            self.activate(self.second)

        self.assertNotEqual(first, link.resolve())
        self.assertFalse(first.exists())
        self.assertEqual({link, link.resolve()}, set(public.iterdir()))
        self.assertEqual({"index.html", *downloads.CLIENTS, downloads.UPDATES}, {f.name for f in link.iterdir()})
        page = (link / "index.html").read_text(encoding="utf-8")
        self.assertIn("/commit/" + "b" * 40, page)
        self.assertIn("@font-face", page)
        self.assertNotIn("{{", page)
        self.assertNotIn(self.secret, page)
        self.assertNotIn(receive.BUNDLE, page)
        self.assertEqual(0o750, link.stat().st_mode & 0o777)
        for file in link.iterdir():
            self.assertEqual(0o640, file.stat().st_mode & 0o777)
            self.assertFalse(file.is_symlink())
        for name in downloads.CLIENTS:
            source = self.base / "artifacts" / self.second / name
            self.assertIn(f'href="/{name}"', page)
            self.assertIn(receive.digest(source), page)
            self.assertEqual(source.read_bytes(), (link / name).read_bytes())
            self.assertFalse(source.samefile(link / name))
        self.assertTrue((self.base / "artifacts" / self.first / receive.WINDOWS).is_file())

    def test_zip_rollback_is_only_available_for_already_stored_releases(self):
        for name in (downloads.LEGACY_WINDOWS, receive.WINDOWS):
            data = release_set([(receive.BUNDLE, package()), (receive.ANDROID, b"apk"), (name, b"PKzip")])
            with self.subTest(name=name), self.assertRaises(ValueError):
                receive.receive(f"store {self.first} {sha256(data).hexdigest()}", BytesIO(data), self.base, self.site)
            self.assertEqual([], list((self.base / "artifacts").iterdir()))

        # Reproduce the layout and manifest written by the previous receiver.
        old = self.base / "artifacts" / self.first
        old.mkdir()
        entries = [(receive.BUNDLE, package()), (downloads.LEGACY_WINDOWS, b"PKzip"), (receive.ANDROID, b"apk")]
        for name, content in entries:
            (old / name).write_bytes(content)
        (old / "SHA256SUMS").write_text("".join(
            f"{sha256(content).hexdigest()}  {name}\n" for name, content in entries))
        (self.site / "legacy-zip.html").write_text(
            f'<a href="/{downloads.LEGACY_WINDOWS}">ZIP</a><a href="/{receive.ANDROID}">APK</a>')
        self.store(self.second)
        link = self.site / "public" / "current"
        with patch("receive.service"), patch("receive.verify"):
            for release, windows in [(self.first, downloads.LEGACY_WINDOWS), (self.second, receive.WINDOWS),
                                     (self.first, downloads.LEGACY_WINDOWS)]:
                self.activate(release)
                expected = {"index.html", windows, receive.ANDROID}
                if release == self.second:
                    expected.add(receive.UPDATES)
                self.assertEqual(expected, {f.name for f in link.iterdir()})
                self.assertIn(f'href="/{windows}"', (link / "index.html").read_text())
            (old / receive.WINDOWS).write_bytes(b"MZsetup")
            with self.assertRaisesRegex(ValueError, "exactly one"):
                self.activate(self.first)

    def test_previous_installer_can_be_reactivated_without_a_feed(self):
        old = self.base / "artifacts" / self.first
        old.mkdir()
        for name, data in [(receive.BUNDLE, package()), (receive.WINDOWS, b"MZold"), (receive.ANDROID, b"apk")]:
            (old / name).write_bytes(data)
        (old / "SHA256SUMS").write_text(receive.checksums(old))
        self.store(self.second)
        link = self.site / "public" / "current"
        with patch("receive.service"), patch("receive.verify"):
            self.activate(self.second)
            self.assertTrue((link / receive.UPDATES).exists())
            self.activate(self.first)
            self.assertFalse((link / receive.UPDATES).exists())
            self.assertEqual((link / receive.WINDOWS).read_bytes(), b"MZold")

    def test_invalid_signature_or_mismatched_downloads_never_reach_storage(self):
        envelope = json.loads(self.updates)
        signature = envelope["signature"]
        envelope["signature"] = ("A" if signature[0] != "A" else "B") + signature[1:]
        for data in (bundle(package(), json.dumps(envelope).encode()),
                     bundle(package(), self.updates, windows=b"MZchanged"),
                     bundle(package(), b"{}"), bundle(package(), b"x" * 8193)):
            with self.assertRaises(ValueError):
                receive.receive(f"store {self.first} {sha256(data).hexdigest()}", BytesIO(data), self.base, self.site)
            self.assertEqual([], list((self.base / "artifacts").iterdir()))

    def test_failed_publication_restores_api_and_keeps_old_downloads(self):
        public = self.site / "public"
        self.store(self.first)
        self.store(self.second)
        with patch("receive.service") as service, patch("receive.verify") as verify:
            self.activate(self.first)
            previous = (public / "current").resolve(strict=True)
            with (self.site / "template.html").open("a") as template:
                template.write("{{unknown}}")
            with self.assertRaisesRegex(ValueError, "Unresolved"):
                self.activate(self.second)
            self.assertEqual([call("restart")] * 3, service.call_args_list)
            self.assertEqual([call(self.first), call(self.second), call(self.first)], verify.call_args_list)
        self.assertEqual(previous, (public / "current").resolve(strict=True))
        self.assertEqual({previous, public / "current"}, set(public.iterdir()))
        self.assertEqual(self.first, (self.base / "current" / "Destructor.Api").read_text())

    def test_publication_refuses_symlinks_and_corrupt_files(self):
        self.store(self.first)
        folder = self.base / "artifacts" / self.first
        apk = folder / receive.ANDROID
        moved = apk.rename(folder / "original.apk")
        apk.symlink_to(moved)
        with self.assertRaisesRegex(ValueError, "Missing client"):
            downloads.publish(folder, self.site)
        apk.unlink()
        apk.write_bytes(b"other")
        with self.assertRaisesRegex(ValueError, "checksum"):
            downloads.publish(folder, self.site)
        self.assertEqual([], list((self.site / "public").iterdir()))

    def test_only_the_active_release_retains_credentials_after_switch(self):
        for release in (self.first, self.second):
            self.store(release)
            with patch("receive.service"), patch("receive.verify"):
                self.activate(release)
        files = list((self.base / "releases").glob("*/" + receive.CONFIG))
        self.assertEqual([(self.base / "current").resolve() / receive.CONFIG], files)

    def test_production_settings_in_a_package_block_activation(self):
        data = bundle(package(extra=[("./" + receive.CONFIG, b"{}")]), self.updates)
        receive.receive(f"store {self.first} {sha256(data).hexdigest()}", BytesIO(data), self.base, self.site)
        with patch("receive.service") as service, self.assertRaises(FileExistsError):
            self.activate(self.first)
        service.assert_not_called()
        self.assertFalse((self.base / "current").is_symlink())
        self.assertEqual([], list((self.base / "releases").iterdir()))

    def test_release_is_atomic_and_only_fixed_package_names_are_accepted(self):
        full = [(name, b"file") for name in receive.PACKAGES]
        for entries in [full[:-1], full + full[:1], full + [("other", b"no")],
                        full + [("../escape", b"no")], full[:-1] + [(receive.ANDROID, b"")]]:
            data = release_set(entries)
            with self.subTest(entries=entries), self.assertRaises(ValueError):
                receive.receive(f"store {self.first} {sha256(data).hexdigest()}", BytesIO(data), self.base, self.site)
            self.assertEqual([], list((self.base / "artifacts").iterdir()))

    def test_a_damaged_client_blocks_activation_of_mismatched_set(self):
        self.store(self.first)
        folder = self.base / "artifacts" / self.first
        (folder / receive.ANDROID).write_bytes(b"damaged")
        with patch("receive.service") as service, self.assertRaises(ValueError):
            self.activate(self.first)
        service.assert_not_called()

    def test_bad_transfer_or_damaged_storage_never_starts_the_api(self):
        with self.assertRaises(ValueError):
            receive.receive(f"store {self.first} {'0' * 64}", BytesIO(b"incomplete"), self.base, self.site)
        self.assertEqual([], list((self.base / "artifacts").iterdir()))
        self.store(self.first)
        (self.base / "artifacts" / self.first / receive.BUNDLE).write_bytes(b"damaged")
        with patch("receive.service") as service, self.assertRaises(ValueError):
            self.activate(self.first)
        service.assert_not_called()
        self.assertFalse((self.base / "current").exists())

    def test_failed_upgrade_restores_previous_release_and_verifies_it(self):
        self.store(self.first)
        self.store(self.second)
        with patch("receive.service") as service, patch("receive.verify") as verify:
            self.activate(self.first)
            previous = (self.base / "current").resolve()
            public = self.site / "public" / "current"
            clients = public.resolve(strict=True)
            verify.side_effect = [RuntimeError("new version did not start"), None]
            with self.assertRaisesRegex(RuntimeError, "did not start"):
                self.activate(self.second)
            self.assertEqual(previous, (self.base / "current").resolve())
            self.assertEqual(clients, public.resolve(strict=True))
            self.assertEqual(self.secret, json.loads((previous / receive.CONFIG).read_text())["Yandex"]["ClientSecret"])
            self.assertEqual([previous], list((self.base / "releases").iterdir()))
            self.assertTrue((self.base / "artifacts" / self.second / receive.BUNDLE).is_file())
            self.assertEqual([call("restart")] * 3, service.call_args_list)
            self.assertEqual([call(self.first), call(self.second), call(self.first)], verify.call_args_list)

    def test_first_activation_failure_stops_the_service(self):
        self.store(self.first)
        with patch("receive.service") as service, patch("receive.verify", side_effect=RuntimeError):
            with self.assertRaises(RuntimeError):
                self.activate(self.first)
            self.assertEqual([call("restart"), call("stop")], service.call_args_list)
        self.assertEqual([], list((self.site / "public").iterdir()))
        self.assertFalse((self.base / "current").is_symlink())
        self.assertEqual([], list((self.base / "releases").iterdir()))

    def test_bad_settings_are_rejected_before_switching_releases(self):
        self.store(self.first)
        invalid_settings = [
            b'{"clientId":"testclient"}', b'{"clientId":"testclient","ownerId":"1"}',
            b'{"clientId":"testclient","clientSecret":"test","extra":true}', b" " * 2049,
            b'{"clientId":"testclient","clientSecret":"truncated', b"null",
        ]
        for value in ("", "test\n", "test space", "x" * 513, 123, None):
            invalid_settings.append(json.dumps({"clientId": "testclient", "clientSecret": value}).encode())
        for invalid in invalid_settings:
            with self.subTest(length=len(invalid)):
                with self.assertRaises(ValueError) as error:
                    receive.receive(f"activate {self.first}", BytesIO(invalid), self.base, self.site)
                self.assertNotIn("test", str(error.exception))
        self.assertFalse((self.base / "current").is_symlink())

    def test_incomplete_package_keeps_the_running_release_and_cleans_up(self):
        self.store(self.first)
        with patch("receive.service"), patch("receive.verify"):
            self.activate(self.first)
        previous = (self.base / "current").resolve()
        data = BytesIO()
        with tarfile.open(fileobj=data, mode="w:gz") as archive:
            archive.addfile(tarfile.TarInfo("appsettings.json"))
        data = BytesIO(bundle(data.getvalue(), self.updates))
        checksum = sha256(data.getvalue()).hexdigest()
        receive.receive(f"store {self.second} {checksum}", data, self.base, self.site)
        with patch("receive.service") as service, self.assertRaisesRegex(ValueError, "executable is missing"):
            self.activate(self.second)
        service.assert_not_called()
        self.assertEqual(previous, (self.base / "current").resolve())
        self.assertEqual([previous], list((self.base / "releases").iterdir()))

    def test_invalid_operation_or_release_id_does_not_change_storage(self):
        for command in ["", "activate latest", f"other {self.first}", f"store {self.first}"]:
            with self.subTest(command=command), self.assertRaises(ValueError):
                receive.receive(command, BytesIO(b""), self.base, self.site)
        self.assertEqual([], list((self.base / "artifacts").iterdir()))
