"""Run a packaged server without an installed .NET runtime or a Yandex account."""

from contextlib import closing
from http.client import HTTPConnection
import json
import os
from pathlib import Path
import socket
import subprocess
import sys
import tempfile
import time


def request(port, path, status):
    with closing(HTTPConnection("127.0.0.1", port, timeout=3)) as connection:
        connection.request("GET", path)
        response = connection.getresponse()
        data = response.read()
        if response.status != status:
            raise RuntimeError(f"{path} returned {response.status}, expected {status}")
        return response, data


def check(directory):
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    with tempfile.TemporaryDirectory(prefix="destructor-smoke-") as work:
        env = dict(os.environ, ASPNETCORE_ENVIRONMENT="Production", HOME=work,
                   ASPNETCORE_URLS=f"http://127.0.0.1:{port}",
                   DatabasePath=f"{work}/test.db", Deployment__Release="local-smoke",
                   Yandex__ClientId="localtest", Yandex__OwnerId="123456",
                   Yandex__RedirectUri="https://tasks.example.org/api/v1/auth/yandex/callback")
        process = subprocess.Popen([str(directory / "Destructor.Api")], cwd=directory, env=env)
        try:
            for _ in range(80):
                if process.poll() is not None:
                    raise RuntimeError("The published server exited during startup")
                try:
                    _, data = request(port, "/health", 200)
                    if json.loads(data) != {"status": "ok", "release": "local-smoke"}:
                        raise RuntimeError("Unexpected health response")
                    break
                except OSError:
                    time.sleep(0.15)
            else:
                raise RuntimeError("Health check timed out")
            request(port, "/api/v1/tasks", 401)
            state, challenge = "s" * 43, "x" * 43
            response, _ = request(port, f"/api/v1/auth/yandex/start?code_challenge={challenge}&state={state}", 302)
            if not response.getheader("Location", "").startswith("https://oauth.yandex.ru/authorize?"):
                raise RuntimeError("Unexpected OAuth destination")
            print("Packaged server passed health, access and OAuth redirect checks.")
        finally:
            process.terminate()
            try:
                process.wait(timeout=8)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()


if __name__ == "__main__":
    check(Path(sys.argv[1]).resolve())
