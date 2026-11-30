#!/usr/bin/env python3
"""Serve OTA manifests/APKs on HTTP port 8090 + UDP discovery beacon (5006), and push via ADB Wi-Fi."""

import argparse
import functools
import http.server
import json
import os
import socket
import socketserver
import subprocess
import threading
import time

ROOT_DIR = "/Users/admin/Downloads/vr ravanhatta"
OTA_DIR = os.path.join(ROOT_DIR, "ota_bundle")
BUILDS_DIR = os.path.join(ROOT_DIR, "Builds")
APK_PATH = os.path.join(BUILDS_DIR, "VRRavanhatta-Quest.apk")


def get_lan_ip():
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.connect(("8.8.8.8", 80))
        ip = s.getsockname()[0]
        s.close()
        return ip
    except Exception:
        return "127.0.0.1"


class MultiRootHandler(http.server.SimpleHTTPRequestHandler):
    def translate_path(self, path):
        clean = path.split("?", 1)[0].split("#", 1)[0].lstrip("/")
        if clean.startswith("Builds/"):
            return os.path.join(BUILDS_DIR, clean[len("Builds/"):])
        return os.path.join(OTA_DIR, clean)


def beacon_loop(lan_ip, http_port, stop_evt):
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
    payload = f"RAVANHATTA_OTA:http://{lan_ip}:{http_port}/manifest.json".encode("utf-8")
    while not stop_evt.is_set():
        try:
            sock.sendto(payload, ("255.255.255.255", 5006))
        except Exception:
            pass
        time.sleep(2.5)
    sock.close()


def push_adb(quest_ip):
    if not os.path.exists(APK_PATH):
        raise FileNotFoundError(f"APK not found yet: {APK_PATH}")
    subprocess.run(["adb", "connect", f"{quest_ip}:5555"], check=True)
    subprocess.run(["adb", "-s", f"{quest_ip}:5555", "install", "-r", APK_PATH], check=True)
    print(f"Successfully pushed OTA APK to Meta Quest at {quest_ip}:5555")


def main():
    parser = argparse.ArgumentParser(description="VR Ravanhatta OTA Server & Wireless Quest Pusher")
    parser.add_argument("--port", type=int, default=8090)
    parser.add_argument("--push-adb", type=str, default="", help="Quest IP for wireless adb install -r")
    args = parser.parse_args()

    if args.push_adb:
        push_adb(args.push_adb)
        return

    os.makedirs(OTA_DIR, exist_ok=True)
    os.makedirs(BUILDS_DIR, exist_ok=True)
    lan_ip = get_lan_ip()

    manifest_path = os.path.join(OTA_DIR, "manifest.json")
    if os.path.exists(manifest_path):
        with open(manifest_path, "r") as f:
            m = json.load(f)
        m["apkUrl"] = f"http://{lan_ip}:{args.port}/Builds/VRRavanhatta-Quest.apk"
        with open(manifest_path, "w") as f:
            json.dump(m, f, indent=2)

    stop_evt = threading.Event()
    t = threading.Thread(target=beacon_loop, args=(lan_ip, args.port, stop_evt), daemon=True)
    t.start()

    socketserver.TCPServer.allow_reuse_address = True
    with socketserver.TCPServer(("0.0.0.0", args.port), MultiRootHandler) as httpd:
        print(f"Serving VR Ravanhatta OTA at http://{lan_ip}:{args.port}/manifest.json (UDP beacon on :5006)")
        try:
            httpd.serve_forever()
        except KeyboardInterrupt:
            stop_evt.set()


if __name__ == "__main__":
    main()
