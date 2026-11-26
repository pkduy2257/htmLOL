import urllib.request

headers = {'User-Agent': 'Mozilla/5.0'}
js_url = 'https://modelviewer.lol/_astro/page.DHErIVMz.js'
req = urllib.request.Request(js_url, headers=headers)
with urllib.request.urlopen(req, timeout=10) as resp:
    code = resp.read().decode('utf-8', errors='ignore')

print("=== CONTENT OF page.DHErIVMz.js ===")
print(code)
