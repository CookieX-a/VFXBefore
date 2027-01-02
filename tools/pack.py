#!/usr/bin/env python3
"""打发布包。先 dotnet build src/VFXBefore -c Release，再运行：

    python tools/pack.py path/to/ffmpeg.exe

ffmpeg.exe 要用 gyan.dev 的 Windows 构建（含 libx264 和 libvpx）。
"""
import json
import pathlib
import re
import sys
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    ffmpeg = pathlib.Path(sys.argv[1])
    found = re.search(rb"(\d+\.\d+(?:\.\d+)?)-essentials_build-www\.gyan\.dev", ffmpeg.read_bytes())
    if not found:
        sys.exit("不是 gyan.dev 的构建，请同时改 packaging/FFmpeg-NOTICE.txt 里的来源说明")

    mod = ROOT / "src" / "VFXBefore"
    info = json.loads((mod / "Info.json").read_text(encoding="utf-8"))
    notice = (ROOT / "packaging" / "FFmpeg-NOTICE.txt").read_text(encoding="utf-8")

    out = ROOT / "dist" / f"VFXBefore-{info['Version']}.zip"
    out.parent.mkdir(exist_ok=True)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        z.write(mod / "bin" / "Release" / "VFXBefore.dll", "VFXBefore/VFXBefore.dll")
        z.write(mod / "Info.json", "VFXBefore/Info.json")
        z.write(ROOT / "LICENSE", "VFXBefore/LICENSE.txt")
        z.write(ffmpeg, "VFXBefore/ffmpeg.exe")
        z.write(ROOT / "packaging" / "FFmpeg-LICENSE.txt", "VFXBefore/FFmpeg-LICENSE.txt")
        z.writestr("VFXBefore/FFmpeg-NOTICE.txt", notice.replace("{version}", found.group(1).decode()))
    print(out)


if __name__ == "__main__":
    main()
