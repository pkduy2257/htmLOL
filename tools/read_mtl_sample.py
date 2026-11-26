mtl_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.mtl"
with open(mtl_path, "r", encoding="utf-8", errors="ignore") as f:
    for i in range(40):
        print(f.readline().strip())
