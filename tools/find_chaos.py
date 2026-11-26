import os

mtl_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.mtl"
with open(mtl_path, "r", encoding="utf-8", errors="ignore") as f:
    for line in f:
        if "chaos_platform" in line.lower():
            print("Found line:", line.strip())
