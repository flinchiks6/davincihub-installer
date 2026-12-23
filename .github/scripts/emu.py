import socket,struct,sys,threading
VARS={'product':'davinci','unlocked':'yes','max-download-size':'0x30000000','partition-size:boot':'0x8000000','partition-size:cache':'0x18000000','partition-size:userdata':'0x1A00000000','partition-size:dtbo':'0x800000','partition-type:userdata':'f2fs','partition-type:boot':'raw'}
def rd(c,n):
    b=b''
    while len(b)<n:
        d=c.recv(min(1<<20,n-len(b)))
        if not d: raise EOFError
        b+=d
    return b
def client(c):
    c.sendall(b'FB01'); print('hs',rd(c,4),flush=True)
    def send(s): c.sendall(struct.pack('>Q',len(s))+s)
    try:
        while True:
            n,=struct.unpack('>Q',rd(c,8)); cmd=rd(c,n).decode(); print('CMD',cmd,flush=True)
            if cmd.startswith('getvar:'):
                v=VARS.get(cmd[7:]); send(b'OKAY'+v.encode() if v is not None else b'FAILGetVar Variable Not found')
            elif cmd.startswith('download:'):
                sz=int(cmd[9:],16); send(b'DATA%08x'%sz); got=0
                while got<sz:
                    n,=struct.unpack('>Q',rd(c,8)); got+=n
                    while n: d=c.recv(min(1<<20,n)); n-=len(d)
                send(b'OKAY')
            elif cmd.startswith(('flash:','erase:','reboot')): send(b'OKAY')
            else: send(b'FAILunknown command')
    except EOFError: c.close()
s=socket.socket(); s.setsockopt(socket.SOL_SOCKET,socket.SO_REUSEADDR,1); s.bind(('127.0.0.1',int(sys.argv[1]))); s.listen(5)
while True: threading.Thread(target=client,args=(s.accept()[0],),daemon=True).start()
