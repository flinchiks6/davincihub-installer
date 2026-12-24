import base64, json, os, sys, glob, io, re, urllib.request
from PIL import Image
want=re.compile(sys.argv[2] if len(sys.argv)>2 else '.')
exact=re.compile(os.environ.get('LOSSLESS') or '$^')
for f in sorted(glob.glob(sys.argv[1]+'/*.png')):
    n=os.path.basename(f)[:-4]
    if not want.search(n): continue
    b=io.BytesIO(); Image.open(f).convert('RGB').save(b,'WEBP',quality=72,method=6,lossless=bool(exact.search(n))); s=base64.b64encode(b.getvalue()).decode()
    parts=[s[i:i+60000] for i in range(0,len(s),60000)]
    for i in range(0,len(parts),2):
        body={"name":f"shot-{n}-{i//2}","head_sha":os.environ['GITHUB_SHA'],"status":"completed","conclusion":"neutral","output":{"title":n,"summary":parts[i],"text":parts[i+1] if i+1<len(parts) else "-"}}
        r=urllib.request.Request(f"https://api.github.com/repos/{os.environ['GITHUB_REPOSITORY']}/check-runs",data=json.dumps(body).encode(),headers={"Authorization":f"Bearer {os.environ['GITHUB_TOKEN']}","Accept":"application/vnd.github+json"})
        print(n,len(s),urllib.request.urlopen(r).status)
