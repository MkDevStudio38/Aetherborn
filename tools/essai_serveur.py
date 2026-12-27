# imite GitHub : /releases/latest/download/F et /releases/download/vX/F -> 302 -> fichier avec Range
import http.server,os,re,sys,json
root=sys.argv[1]
class H(http.server.BaseHTTPRequestHandler):
    protocol_version='HTTP/1.1'
    def log_message(s,*a): pass
    def end(s,c,h={},b=b''):
        s.send_response(c); [s.send_header(k,v) for k,v in h.items()]; s.send_header('Content-Length',str(len(b))); s.end_headers(); s.wfile.write(b)
    def do_GET(s):
        latest=open(root+'/latest').read().strip()
        m=re.match(r'/releases/(latest/download|download/v([^/]+))/(.+)$',s.path)
        if m: return s.end(302,{'Location':f'/blob/{m[2] or latest}/{m[3]}'})
        p=root+s.path.replace('/blob','')
        if not os.path.exists(p): return s.end(404)
        d=open(p,'rb'); r=s.headers.get('Range'); n=os.path.getsize(p)
        if r:
            a,b=map(int,r[6:].split('-')); d.seek(a); x=d.read(b-a+1)
            if os.path.exists(root+'/casse'): x=b'\0'*len(x)
            open(root+'/log','a').write(f'{s.path} {len(x)}\n'); return s.end(206,{'Content-Range':f'bytes {a}-{b}/{n}'},x)
        s.end(200,{},d.read())
http.server.ThreadingHTTPServer(('127.0.0.1',8765),H).serve_forever()
