from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest.mock import call, patch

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


def bundle(server):
    return release_set([(receive.BUNDLE, server), (receive.ANDROID, b"apk"), (receive.WINDOWS, b"zip")])


class DeliveryTests(unittest.TestCase):
    secret = "demo-test+/=&%"
    first = "a" * 40 + "-123-1"
    second = "b" * 40 + "-234-1"

    def setUp(self):
        self.enterContext(patch("receive.service", side_effect=AssertionError("Unexpected systemd call")))
        self.enterContext(patch("receive.verify", side_effect=AssertionError("Unexpected HTTP request")))
        root = tempfile.TemporaryDirectory()
        self.addCleanup(root.cleanup)
        self.base = Path(root.name)
        for folder in ("artifacts", "releases"):
            (self.base / folder).mkdir()

    def store(self, release):
        data = bundle(package(release.encode()))
        receive.receive(f"store {release} {sha256(data).hexdigest()}", BytesIO(data), self.base)

    def activate(self, release):
        config = json.dumps({"clientId": "testclient", "clientSecret": self.secret}).encode()
        receive.receive(f"activate {release}", BytesIO(config), self.base)

    def test_delivery_keeps_the_build_separate_from_running_api_and_settings(self):
        self.store(self.first)
        folder = self.base / "artifacts" / self.first
        self.assertEqual({"SHA256SUMS", *receive.PACKAGES}, {p.name for p in folder.iterdir()})
        self.assertEqual(b"apk", (folder / receive.ANDROID).read_bytes())
        self.assertEqual(b"zip", (folder / receive.WINDOWS).read_bytes())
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

    def test_only_the_active_release_retains_credentials_after_switch(self):
        for release in (self.first, self.second):
            self.store(release)
            with patch("receive.service"), patch("receive.verify"):
                self.activate(release)
        files = list((self.base / "releases").glob("*/" + receive.CONFIG))
        self.assertEqual([(self.base / "current").resolve() / receive.CONFIG], files)

    def test_production_settings_in_a_package_block_activation(self):
        data = bundle(package(extra=[("./" + receive.CONFIG, b"{}")]))
        receive.receive(f"store {self.first} {sha256(data).hexdigest()}", BytesIO(data), self.base)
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
                receive.receive(f"store {self.first} {sha256(data).hexdigest()}", BytesIO(data), self.base)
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
            receive.receive(f"store {self.first} {'0' * 64}", BytesIO(b"incomplete"), self.base)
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
            verify.side_effect = [RuntimeError("new version did not start"), None]
            with self.assertRaisesRegex(RuntimeError, "did not start"):
                self.activate(self.second)
            self.assertEqual(previous, (self.base / "current").resolve())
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
                    receive.receive(f"activate {self.first}", BytesIO(invalid), self.base)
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
        data = BytesIO(bundle(data.getvalue()))
        checksum = sha256(data.getvalue()).hexdigest()
        receive.receive(f"store {self.second} {checksum}", data, self.base)
        with patch("receive.service") as service, self.assertRaisesRegex(ValueError, "executable is missing"):
            self.activate(self.second)
        service.assert_not_called()
        self.assertEqual(previous, (self.base / "current").resolve())
        self.assertEqual([previous], list((self.base / "releases").iterdir()))

    def test_invalid_operation_or_release_id_does_not_change_storage(self):
        for command in ["", "activate latest", f"other {self.first}", f"store {self.first}"]:
            with self.subTest(command=command), self.assertRaises(ValueError):
                receive.receive(command, BytesIO(b""), self.base)
        self.assertEqual([], list((self.base / "artifacts").iterdir()))
