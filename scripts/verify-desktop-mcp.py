#!/usr/bin/env python3
"""Smoke-test NovelForgeEngine.Desktop with the XamlMcp stdio MCP server.

Launches the Debug build of NovelForgeEngine.Desktop (which calls
this.AttachXamlMcp() under #if DEBUG), connects via `xamlmcp`, and verifies:
  1. initialize + tools/list
  2. list-apps discovers the running Avalonia 12 app
  3. attach succeeds with tree/screenshot capabilities
  4. tree returns the live visual tree
  5. screenshot returns a PNG image
"""

from __future__ import annotations

import argparse
import base64
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path


def find_repo_root() -> Path:
    return Path(__file__).resolve().parent.parent


def build_app_env() -> dict[str, str]:
    env = os.environ.copy()
    home_dotnet = Path.home() / ".dotnet"
    if (home_dotnet / "dotnet").is_file():
        env["DOTNET_ROOT"] = str(home_dotnet)
        env["PATH"] = f"{home_dotnet}:{home_dotnet / 'tools'}:{env.get('PATH', '')}"
    return env


def build_mcp_command_and_env() -> tuple[list[str], dict[str, str]]:
    env = os.environ.copy()
    tool_path = Path.home() / ".dotnet" / "tools" / "xamlmcp"
    if shutil.which("xamlmcp"):
        cmd = [shutil.which("xamlmcp") or "xamlmcp"]
    elif tool_path.is_file():
        cmd = [str(tool_path)]
    elif shutil.which("dnx"):
        cmd = ["dnx", "XamlMcp.Server@1.0.0"]
    else:
        raise SystemExit("ERROR: Neither `xamlmcp` nor `dnx` found on PATH.")

    # XamlMcp.Server 1.0.0 targets .NET 10. Prefer /usr/lib/dotnet if present;
    # otherwise allow rolling forward to a newer runtime (e.g. .NET 11).
    if Path("/usr/lib/dotnet/shared/Microsoft.NETCore.App").is_dir():
        env["DOTNET_ROOT"] = "/usr/lib/dotnet"
        env["PATH"] = f"/usr/lib/dotnet:{env.get('PATH', '')}"
    else:
        env.setdefault("DOTNET_ROLL_FORWARD", "Major")
    return cmd, env


def main() -> int:
    parser = argparse.ArgumentParser(description="Verify NovelForgeEngine.Desktop via XamlMcp")
    parser.add_argument("--build", action="store_true", help="Build Debug configuration before launching")
    parser.add_argument("--timeout", type=float, default=15.0, help="Seconds to wait for app discovery")
    parser.add_argument("--save-screenshot", type=Path, help="Optional path to write the captured PNG")
    args = parser.parse_args()

    repo_root = find_repo_root()
    csproj = repo_root / "src" / "NovelForgeEngine.Desktop" / "NovelForgeEngine.Desktop.csproj"
    app_env = build_app_env()

    if args.build:
        subprocess.run(
            ["dotnet", "build", str(csproj), "-c", "Debug"],
            cwd=repo_root,
            env=app_env,
            check=True,
        )

    mcp_cmd, mcp_env = build_mcp_command_and_env()

    app = subprocess.Popen(
        ["dotnet", "run", "--no-build", "-c", "Debug", "--project", str(csproj)],
        cwd=repo_root,
        env=app_env,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    mcp: subprocess.Popen[str] | None = None
    try:
        mcp = subprocess.Popen(
            mcp_cmd,
            cwd=repo_root,
            env=mcp_env,
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            bufsize=1,
        )
        assert mcp.stdin is not None and mcp.stdout is not None and mcp.stderr is not None

        def send(msg: dict[str, object]) -> None:
            mcp.stdin.write(json.dumps(msg) + "\n")
            mcp.stdin.flush()

        def recv() -> dict[str, object]:
            while True:
                line = mcp.stdout.readline()
                if not line:
                    err = mcp.stderr.read()
                    raise RuntimeError(f"MCP EOF. stderr={err}")
                line = line.strip()
                if line:
                    return json.loads(line)

        next_id = 1

        def call_tool(name: str, arguments: dict[str, object]) -> dict[str, object]:
            nonlocal next_id
            req_id = next_id
            next_id += 1
            send({
                "jsonrpc": "2.0",
                "id": req_id,
                "method": "tools/call",
                "params": {"name": name, "arguments": arguments},
            })
            resp = recv()
            if "error" in resp:
                raise RuntimeError(f"Tool {name} failed: {resp['error']}")
            return resp.get("result", {})  # type: ignore[return-value]

        send({
            "jsonrpc": "2.0",
            "id": next_id,
            "method": "initialize",
            "params": {
                "protocolVersion": "2025-03-26",
                "capabilities": {},
                "clientInfo": {"name": "verify-desktop-mcp", "version": "1.0.0"},
            },
        })
        next_id += 1
        init = recv()
        server_info = init.get("result", {}).get("serverInfo", {})  # type: ignore[union-attr]
        print(f"OK initialize: {server_info.get('name')} {server_info.get('version')}")
        send({"jsonrpc": "2.0", "method": "notifications/initialized", "params": {}})

        # Poll list-apps until NovelForgeEngine.Desktop appears
        deadline = time.monotonic() + args.timeout
        instance_id: str | None = None
        while time.monotonic() < deadline:
            if app.poll() is not None:
                err = app.stderr.read().decode(errors="replace") if app.stderr else ""
                raise RuntimeError(f"App exited early with code {app.returncode}: {err}")
            res = call_tool("list-apps", {})
            for item in res.get("content", []):  # type: ignore[attr-defined]
                if item.get("type") == "text":
                    payload = json.loads(item["text"])
                    for entry in payload.get("apps", []):
                        if entry.get("processName") == "NovelForgeEngine.Desktop":
                            instance_id = entry["instanceId"]
                            print(
                                f"OK list-apps: {entry['processName']} "
                                f"({entry['frameworkId']} {entry['frameworkVersion']}, pid={entry['pid']})"
                            )
                            break
            if instance_id:
                break
            time.sleep(0.5)

        if not instance_id:
            raise RuntimeError("Timed out waiting for NovelForgeEngine.Desktop in list-apps")

        attach = call_tool("attach", {"instanceId": instance_id})
        attach_data = json.loads(attach["content"][0]["text"])  # type: ignore[index]
        tools = attach_data.get("tools", {})
        if not (tools.get("tree") and tools.get("screenshot")):
            raise RuntimeError(f"Unexpected capabilities: {tools}")
        print(f"OK attach: tree={tools.get('tree')} screenshot={tools.get('screenshot')} bindings={tools.get('bindings')}")

        tree = call_tool("tree", {})
        tree_text = tree["content"][0]["text"]  # type: ignore[index]
        if "MainWindow" not in tree_text:
            raise RuntimeError(f"MainWindow missing from visual tree: {tree_text[:400]}")
        print("OK tree: MainWindow found")

        shot = call_tool("screenshot", {})
        img_item = next(
            (c for c in shot.get("content", []) if c.get("type") == "image"),  # type: ignore[attr-defined]
            None,
        )
        if img_item is None or img_item.get("mimeType") != "image/png":
            raise RuntimeError(f"Screenshot did not return image/png: {shot}")
        png_bytes = base64.b64decode(img_item["data"])
        if args.save_screenshot:
            args.save_screenshot.parent.mkdir(parents=True, exist_ok=True)
            args.save_screenshot.write_bytes(png_bytes)
            print(f"OK screenshot: {len(png_bytes)} bytes saved to {args.save_screenshot}")
        else:
            print(f"OK screenshot: {len(png_bytes)} bytes (image/png)")

        call_tool("detach", {})
        print("OK detach")
        return 0
    finally:
        if mcp and mcp.poll() is None:
            mcp.terminate()
            try:
                mcp.wait(timeout=3)
            except subprocess.TimeoutExpired:
                mcp.kill()
        if app.poll() is None:
            app.terminate()
            try:
                app.wait(timeout=3)
            except subprocess.TimeoutExpired:
                app.kill()


if __name__ == "__main__":
    sys.exit(main())
