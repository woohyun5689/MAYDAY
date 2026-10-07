"""Execute authoring scripts through Painter's official localhost scripting interface."""
import base64, http.client, json, sys
from pathlib import Path

def send(code):
    connection=http.client.HTTPConnection('localhost',60041,timeout=1200)
    execution='exec('+repr(code)+', globals(), globals())'
    body=json.dumps({'python':base64.b64encode(execution.encode('utf-8')).decode('ascii')})
    connection.request('POST','/run.json',body,{'Content-Type':'application/json','Accept':'application/json'})
    response=connection.getresponse();data=response.read().decode('utf-8');connection.close()
    if response.status!=200:raise RuntimeError(f'Painter authoring request: HTTP {response.status}: {data}')
    try:
        status=json.loads(data)
        if isinstance(status,dict) and 'error' in status:raise RuntimeError(status['error'])
    except json.JSONDecodeError:pass
    print(data)

if __name__=='__main__':send(Path(sys.argv[1]).read_text(encoding='utf-8'))
