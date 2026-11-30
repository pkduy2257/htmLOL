#!/usr/bin/env python3
"""Làm phẳng perf.json của harness thành telemetry mà gemini-vfx-reviewer yêu cầu.

Dùng: python tools/qa/flatten_perf.py <perf.json> [out.json]
Đầu ra: {perfSamples:{tên:{avgFps,fps,setPass,gpuMs,govScale,vfxCulled}}, browserErrorCount, pageErrorCount, soundLengthWarningCount, ...}
"""
import json
import sys

src = json.load(open(sys.argv[1], encoding="utf-8"))
keys = ["avgFps", "fps", "onePctLowFps", "gpuMs", "gpuMsMax", "setPass", "setPassMax", "govScale", "vfxCulled", "usingWebGlTimerQuery"]
samples = {}
for name, s in src.get("perf", {}).items():
    samples[name] = {k: s[k] for k in keys if k in s}
out = {
    "perfSamples": samples,
    "browserErrorCount": len(src.get("consoleIssues", [])) + len(src.get("httpErrors", [])),
    "pageErrorCount": len(src.get("pageErrors", [])),
    "soundLengthWarningCount": src.get("soundLengthWarningCount", 0),
}
text = json.dumps(out, ensure_ascii=False)
if len(sys.argv) > 2:
    open(sys.argv[2], "w", encoding="utf-8").write(text)
print(text)
