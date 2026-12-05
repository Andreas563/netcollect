import json
src=open('index.src.html',encoding='utf-8').read()
tpl={'core':open('scripts/core.py',encoding='utf-8').read(),'sessions':open('scripts/create_sessions.py',encoding='utf-8').read(),'scan':open('scripts/scan.ps1',encoding='utf-8').read()}
parser=open('parser.js',encoding='utf-8').read().replace("if (typeof module !== 'undefined') module.exports = Parser;","")
app='\n'.join(open(f,encoding='utf-8').read() for f in ['app1.js','models.js','app2.js','app4.js','app3.js'])
t='const TPL = '+json.dumps(tpl).replace('</','<\\/')+';'
out=src.replace('/*PARSER*/',parser).replace('/*TEMPLATES*/',t).replace('/*APP*/',app)
import sys,os
dst=sys.argv[1] if len(sys.argv)>1 else os.path.join('dist','NETCOLLECT.html')
os.makedirs(os.path.dirname(dst) or '.',exist_ok=True)
open(dst,'w',encoding='utf-8',newline='\n').write(out)
print(len(out))
