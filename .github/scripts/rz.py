import urllib.request,zipfile,io,sys
class R(io.RawIOBase):
    def __init__(s,u):
        s.u=u;s.p=0
        r=urllib.request.urlopen(urllib.request.Request(u,headers={'Range':'bytes=0-0'}))
        print(r.status,r.headers.get('Content-Range'),r.geturl()[:90]); s.n=int(r.headers['Content-Range'].split('/')[1])
    def seekable(s):return True
    def readable(s):return True
    def tell(s):return s.p
    def seek(s,o,w=0):
        s.p=o if w==0 else s.p+o if w==1 else s.n+o; return s.p
    def read(s,n=-1):
        if n<0:n=s.n-s.p
        if n==0 or s.p>=s.n:return b''
        r=urllib.request.urlopen(urllib.request.Request(s.u,headers={'Range':f'bytes={s.p}-{min(s.n,s.p+n)-1}'})); d=r.read(); s.p+=len(d); return d
z=zipfile.ZipFile(R(sys.argv[1]))
for i in z.infolist(): print(i.filename,i.file_size,i.compress_size,i.compress_type,hex(i.CRC),hex(i.flag_bits),i.create_system,i.extra.hex()[:80])
for i in z.infolist():
    if i.file_size<100000 and not i.is_dir(): print('---',i.filename);print(z.read(i).decode(errors='replace')[:6000])
