import os,json,time,re,sqlite3,datetime,contextlib
from pathlib import Path
import zstandard
home=Path.home()
db=Path(os.environ['APPDATA'])/'orca/agent-session-domain.db'
patterns=[
 ('Codex','.codex/sessions/*/*/*/rollout-*.jsonl'),('Codex','.codex-deepseek/sessions/*/*/*/rollout-*.jsonl'),
 ('Kimi Code','.kimi-code/sessions/*/*/agents/main/wire.jsonl'),
 ('DSH','.dsh/sessions/*/*/session*.jsonl*'),
 *[('Antigravity','.gemini/'+folder+'/brain/*/.system_generated/logs/transcript.jsonl') for folder in ('antigravity','antigravity-cli','antigravity-ide')],
 ('Claude Code','.claude/projects/*/*.jsonl')]
def stamp(v):
 if not v:return 0
 if isinstance(v,str):return datetime.datetime.fromisoformat(v.replace('Z','+00:00')).timestamp()
 return v/1000 if v>1e11 else v
def clean(v):
 if isinstance(v,list):v=' '.join(i.get('text','') for i in v if isinstance(i,dict) and i.get('type') in ('input_text','text'))
 if not isinstance(v,str):return ''
 request=re.search(r'<USER_REQUEST>(.*?)</USER_REQUEST>',v,re.S)
 if request:v=request.group(1)
 v=re.sub(r'<system-reminder>.*?</system-reminder>','',v,flags=re.S).strip()
 if v.startswith(('<','You are working inside Orca','[Request interrupted')):return ''
 if re.search(r'(?i)password|token|密钥|密码|api.?key|sk-|bearer |https?://|[a-z0-9_-]{28}',v):return '私密任务'
 return ' '.join(v.split())[:65]
def outcome(reason):
 if reason in ('success','completed','done','end_turn','stop'):return '已完成'
 if reason in ('failed','failure','error','ERROR','FAILED'):return '失败'
 return '已中断'
class Job:
 cwd=''
 def __init__(self,name,key):
  self.name=name;self.key=key;self.start=self.last=self.end=self.count=0
  self.title='';self.stage='正在处理';self.state='进行中'
 def begin(self,t,title=''):
  self.__init__(self.name,self.key);self.start=self.last=t;self.title=clean(title)
 def step(self,label='调用工具',n=1):
  self.stage=label;self.count+=n
 def finish(self,t,state):
  self.state=state;self.end=self.last=t
 def visible(self,now):
  return self.start and (now-self.end<300 if self.end else now-self.last<3600)
 def event(self,x):
  if not self.cwd:
   v=x.get('cwd') or (x.get('payload') or {}).get('cwd') or next(iter((x.get('workspacePrimaryByWorkspace') or {}).values()),'')
   if self.name=='Antigravity' and not v:
    for call in x.get('tool_calls') or []:
     args=call.get('args',{})
     if isinstance(args,dict):
      v=args.get('Cwd') or args.get('cwd') or args.get('WorkingDirectory') or args.get('DirectoryPath')
      if v:break
   if isinstance(v,str) and re.match(r'^[A-Za-z]:[\\/]',v):self.cwd=v
  k=x.get('type');t=stamp(x.get('timestamp') or x.get('time') or x.get('created_at')) or self.last
  if self.name=='Codex':
   p=x.get('payload') or {};kind=p.get('type')
   if k=='event_msg':
    if kind=='task_started':self.begin(t)
    elif kind=='task_complete':self.finish(t,'已完成')
    elif kind in ('turn_aborted','task_aborted'):self.finish(t,'已中断')
    elif kind=='user_message' and not self.title:self.title=clean(p.get('message'))
    elif kind=='exec_command_end':self.stage='分析结果'
   elif k=='response_item':
    if p.get('role')=='user' and not self.title:self.title=clean(p.get('content'))
    elif kind in ('function_call','custom_tool_call'):self.step({'apply_patch':'编辑文件','exec_command':'执行命令','request_user_input_async':'等待确认','wait':'等待结果','web.run':'检索资料'}.get(p.get('name'),'调用工具'))
    elif kind in ('function_call_output','custom_tool_call_output'):self.stage='分析结果'
    elif kind=='reasoning':self.stage='思考中'
  elif self.name=='Kimi Code':
   if k=='turn.prompt':self.begin(t,x.get('input'))
   elif k in ('turn.ended','prompt.completed'):self.finish(t,outcome(x.get('reason')))
   elif k=='context.append_loop_event' and x['event']['type']=='step.start':self.step('执行步骤')
  elif self.name=='DSH':
   data=x.get('data') or {}
   if k=='turn/start':self.begin(t)
   elif k=='user/message' and not self.title:self.title=clean(data.get('content'))
   elif k=='tool/call':self.step()
   elif k=='step/start':self.stage='思考中'
   elif k=='turn/end':self.finish(t,outcome(data.get('reason',{}).get('kind')))
  elif self.name=='Antigravity':
   if k=='USER_INPUT':self.begin(t,x.get('content'))
   elif x.get('status') in ('FAILED','ERROR','CANCELLED'):self.finish(t,outcome(x['status']))
   elif k=='PLANNER_RESPONSE':
    if x.get('tool_calls'):self.step(n=len(x['tool_calls']))
    elif x.get('status')=='DONE' and x.get('content'):self.finish(t,'已完成')
  elif self.name=='Claude Code':
   m=x.get('message') or {}
   if k=='user' and clean(m.get('content')):self.begin(t,m['content'])
   elif k=='assistant':
    if m.get('stop_reason')=='end_turn':self.finish(t,'已完成')
    elif m.get('stop_reason')=='tool_use':self.step()
  if not self.end:self.last=max(t,self.last)
def orca():
 if not db.exists():return {},{}
 jobs={};links={}
 with contextlib.closing(sqlite3.connect(db.as_uri()+'?mode=ro',uri=True,timeout=.15)) as c:
  for sid,raw in c.execute("select session_id,record_json from agent_session_records"):
   r=json.loads(raw);v=r.get('lastTurn') or {}
   for link in r.get('providerHandleChain',[]):
    ident=link.get('handle',{}).get('nativeId')
    if ident:links[ident]=sid
   j=Job('Orca · '+str(r.get('provider','')).upper(),sid)
   t=stamp(v.get('at') or r.get('updatedAt'))
   j.begin(t,v.get('prompt') or r.get('conversationName'))
   row=c.execute("select lifecycle_state,ordinal,turn_completed_at,json_extract(payload_json,'$.observedAt'),json_extract(payload_json,'$.body.prompt') from journal_items where session_id=? and kind='turn' and hidden=0 order by epoch desc,ordinal desc limit 1",(sid,)).fetchone()
   if row and row[0] and row[0] not in ('completed','interrupted','failed','cancelled','aborted'):
    j.begin(stamp(row[3]) or t,row[4] or r.get('conversationName'))
    j.last=max(j.start,stamp(r.get('updatedAt')))
    j.count=c.execute("select count(*) from journal_items where session_id=? and ordinal>? and kind='tool-call'",(sid,row[1])).fetchone()[0]
    if j.count:j.stage='执行工具'
   elif v.get('state')=='settled':j.finish(t,outcome(v.get('outcome')))
   elif not v.get('state'):continue
   if row and row[2] and j.end and abs(stamp(row[2])-j.end)<60 and row[3]:j.start=stamp(row[3])
   j.cwd=(r.get('location') or {}).get('workspaceId','').split('::workspace:')[0].split('::')[-1]
   jobs[sid]=j
 return jobs,links
class Reader:
 def __init__(self):
  self.cache={};self.files={};self.next=0;self.jobs={};self.links={};self.sig=None
 def read(self,name,p,now):
  st=p.stat();sig=(st.st_size,st.st_mtime_ns)
  prev=self.cache.get(p)
  if prev and prev[0]==sig:return prev[2]
  if not prev and st.st_mtime<now-86400:
   self.cache[p]=sig,0,None;return
  key={'Codex':p.stem[-36:],'Kimi Code':p.parents[2].name,'Antigravity':p.parents[2].name,'DSH':p.parent.name.removeprefix('session-')}.get(name,p.stem)
  j=Job(name,key);pos=0
  if name=='Antigravity':
   try:
    from urllib.parse import unquote
    with contextlib.closing(sqlite3.connect((p.parents[4]/'conversation_summaries.db').as_uri()+'?mode=ro',uri=True,timeout=.1)) as c:
     value=c.execute('select workspace_uris from conversation_summaries where conversation_id=?',(key,)).fetchone()
     if value and value[0]:
      j.cwd=unquote(value[0].strip('[]"').split(',')[0].removeprefix('file:///'))
   except Exception:pass
  compressed=p.suffix in ('.zstd','.zst')
  with p.open('rb') as raw:
   if compressed:
    import io
    f=io.BufferedReader(zstandard.ZstdDecompressor().stream_reader(raw,read_across_frames=True))
   else:
    f=raw
    if prev and prev[2] and prev[0][0]<sig[0] and name!='Antigravity':
     pos,j=prev[1:];f.seek(pos)
   for line in f:
    try:x=json.loads(line)
    except ValueError:continue
    pos+=len(line)
    try:j.event(x)
    except (ValueError,TypeError,AttributeError,KeyError):pass
  if name=='Antigravity' and not j.cwd:
   candidate=p.parents[2]/'scratch'
   j.cwd=str(candidate if candidate.is_dir() else p.parents[2])
  self.cache[p]=sig,pos,j
  return j
 def poll(self):
  now=time.time()
  if now>=self.next:
   self.files={p:n for n,g in patterns for p in home.glob(g)}
   self.next=now+3
  try:
   sig=tuple((p.stat().st_mtime_ns,p.stat().st_size) for p in [db,Path(str(db)+'-wal')] if p.exists())
   if sig!=self.sig or now>=getattr(self,'refresh',0):
    self.jobs,self.links=orca();self.sig=sig;self.refresh=now+5
  except Exception:pass
  rows={k:v for k,v in self.jobs.items() if v.visible(now)}
  for p,n in self.files.items():
   try:j=self.read(n,p,now)
   except Exception:continue
   if not j or not j.visible(now):continue
   sid=self.links.get(j.key)
   if sid:
    if sid in rows and rows[sid].end and rows[sid].last>=j.last-2:
     if j.start<=rows[sid].end:rows[sid].start=j.start
     rows[sid].count=j.count
     continue
    import copy
    j=copy.copy(j);j.name='Orca · '+n
    if not j.title and sid in rows:j.title=rows[sid].title
    if not j.cwd and sid in rows:j.cwd=rows[sid].cwd
   rows[sid or j.key]=j
  return sorted(rows.values(),key=lambda j:(bool(j.end),-j.start))

