import os

p1 = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.obj"
p2 = r"D:\github-code\game test\SummonersRift\SummonersRift\Source\base.obj"

print(f"SummonersRift.obj: {os.path.getsize(p1)} bytes")
print(f"Source/base.obj:   {os.path.getsize(p2)} bytes")

# Check if they are identical or different
with open(p1, "rb") as f1, open(p2, "rb") as f2:
    head1 = f1.read(500)
    head2 = f2.read(500)
    print("Head identical:", head1 == head2)
