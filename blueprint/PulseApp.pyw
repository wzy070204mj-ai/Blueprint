import sys,os,time,math,ctypes,traceback
from pathlib import Path
base=Path(sys.executable).parent.parent/'Config' if getattr(sys,'frozen',False) else Path(__file__).resolve().parent
sys.path.insert(0,str(base/'lib'))
from sources import *
from PySide6.QtCore import *
from PySide6.QtGui import *
from PySide6.QtWidgets import *
user=ctypes.windll.user32
kernel=ctypes.windll.kernel32
user.GetForegroundWindow.restype=ctypes.c_void_p
def focusProcess(exeName):
 target=exeName.lower()
 found=[]
 WNDENUMPROC=ctypes.WINFUNCTYPE(ctypes.c_bool,ctypes.c_void_p,ctypes.c_void_p)
 def cb(hwnd,_):
  if not user.IsWindowVisible(ctypes.c_void_p(hwnd)):return True
  if user.GetWindowTextLengthW(ctypes.c_void_p(hwnd))<=0:return True
  pid=ctypes.c_ulong()
  user.GetWindowThreadProcessId(ctypes.c_void_p(hwnd),ctypes.byref(pid))
  if not pid.value:return True
  h=kernel.OpenProcess(0x1000,False,pid.value)
  if not h:return True
  try:
   buf=ctypes.create_unicode_buffer(520)
   size=ctypes.c_ulong(520)
   if kernel.QueryFullProcessImageNameW(ctypes.c_void_p(h),0,buf,ctypes.byref(size)):
    if Path(buf.value).name.lower()==target:
     found.append(hwnd)
     return False
  finally:
   kernel.CloseHandle(ctypes.c_void_p(h))
  return True
 user.EnumWindows(WNDENUMPROC(cb),0)
 if not found:return False
 hwnd=ctypes.c_void_p(found[0])
 if user.IsIconic(hwnd):user.ShowWindow(hwnd,9)
 else:user.ShowWindow(hwnd,5)
 user.BringWindowToTop(hwnd)
 user.SetForegroundWindow(hwnd)
 return True
def openAntigravity():
 if focusProcess('Antigravity.exe'):return True
 candidates=[
  Path(os.environ.get('LOCALAPPDATA',''))/'Programs'/'antigravity'/'Antigravity.exe',
  home/'Desktop'/'Antigravity.lnk',
  Path(os.environ.get('PUBLIC',''))/'Desktop'/'Antigravity.lnk',
  Path(os.environ.get('APPDATA',''))/'Microsoft'/'Windows'/'Start Menu'/'Programs'/'Antigravity'/'Antigravity.lnk'
 ]
 for p in candidates:
  if p.is_file():
   try:os.startfile(str(p));return True
   except OSError:pass
 return False
def onDesktop(hwnd=None):
 if hwnd is None:hwnd=user.GetForegroundWindow()
 if not hwnd:return False
 buf=ctypes.create_unicode_buffer(128)
 user.GetClassNameW(ctypes.c_void_p(hwnd),buf,128)
 return buf.value in ('Progman','WorkerW')
def changeMode(keys,desktop):
 for k in keys:
  f=base/(k+'.desktop')
  if desktop:f.touch()
  else:f.unlink(missing_ok=True)
QtHigh=Qt.AlignmentFlag.AlignVCenter
def ink(hexcode,a=255):
 c=QColor(hexcode);c.setAlpha(a);return c
def pen(c,w):
 return QPen(c,w,Qt.PenStyle.SolidLine,Qt.PenCapStyle.RoundCap,Qt.PenJoinStyle.RoundJoin)
def stroke(p,x,y,size,color):
 p.setPen(pen(color,2))
 for n,q in enumerate([.23,.59,1,.46,.72]):
  xx=x+n*size/4;p.drawLine(QPointF(xx,y-q*size*.48),QPointF(xx,y+q*size*.48))
def icon():
 pix=QPixmap(64,64);pix.fill(Qt.transparent);p=QPainter(pix);p.setRenderHint(QPainter.Antialiasing)
 p.setBrush(QColor('#222238'));p.setPen(Qt.NoPen);p.drawRoundedRect(0,0,64,64,18,18)
 p.scale(2,2);stroke(p,7,16,18,QColor('#a6dcff'));p.end();return QIcon(pix)
class Monitor(QThread):
 updated=Signal(object)
 def run(self):
  import copy
  r=Reader()
  while not self.isInterruptionRequested():
   try:self.updated.emit(copy.deepcopy(r.poll()))
   except Exception:pass
   self.msleep(1250)
def identity(job):
 # A new turn in the same conversation is a new task.
 return job.key,job.start

def smooth(t):
 t=max(0,min(1,t))
 return t*t*(3-2*t)

class Pulse(QWidget):
 motionDuration=.68
 def __init__(self,preview=False):
  super().__init__(None,Qt.FramelessWindowHint|Qt.Tool|Qt.WindowStaysOnTopHint|Qt.WindowDoesNotAcceptFocus)
  self.setWindowTitle('Blueprint Pulse')
  self.setAttribute(Qt.WA_TranslucentBackground)
  self.setAttribute(Qt.WA_ShowWithoutActivating)
  self.zoom=1;self.alpha=1;self.dx=self.dy=0;self.rows=[];self.offset=0;self.hideTitles=False;self.silent=False;self.mini=False
  self.cfg=QSettings(str(base/'preferences.ini'),QSettings.IniFormat)
  self.hideTitles=self.cfg.value('privacy',False,type=bool)
  self.motion={}
  self.previous=None
  self.anim=QTimer(self);self.anim.setTimerType(Qt.PreciseTimer)
  self.anim.timeout.connect(self.animate)
  self.fade=QPropertyAnimation(self,b'windowOpacity');self.fade.setDuration(260)
  self.fade.finished.connect(self.done)
  if preview:return
  self.tray=QSystemTrayIcon(icon(),self)
  self.menu=QMenu()
  self.latest=[];self.blocked=False
  self.cleared=float(self.cfg.value('clearedAt',0))
  self.setMouseTracking(True)
  self.menu.setStyleSheet('QMenu {background:#191c29; color:#e3e9ff; padding:5px; border:1px solid #404256; font: 10pt "Microsoft YaHei UI"} QMenu::item {padding:7px 20px} QMenu::item:selected {background:#373852;border-radius:5px}')
  for label,field in [('隐藏任务标题','hideTitles'),('仅显示数量','mini'),('暂停显示','silent')]:
   act=self.menu.addAction(label);act.setCheckable(True);act.setChecked(getattr(self,field))
   act.toggled.connect(lambda checked,f=field:self.toggle(f,checked))
  self.menu.addSeparator()
  for title,keys in [('两个组件一起设置',('pulse','island')),('任务浮窗',('pulse',)),('灵动岛',('island',))]:
   sub=self.menu.addMenu(title)
   for label,desktop in [('仅桌面显示',True),('跨应用显示',False)]:
    action=sub.addAction(label);action.setCheckable(True)
    action.triggered.connect(lambda checked,k=keys,d=desktop:changeMode(k,d))
    sub.aboutToShow.connect(lambda a=action,k=keys,d=desktop:a.setChecked(all((base/(s+'.desktop')).exists()==d for s in k)))
  self.menu.addSeparator()
  self.clearAct=self.menu.addAction('一键清除所有已完成任务',self.clearDone)
  self.menu.addAction('打开记事与闹钟',lambda:os.startfile(str(base.parent/'BlueNotes.exe')))
  self.menu.addAction('退出 Blueprint Pulse',app.quit)
  self.visibilityTimer=QTimer(self);self.visibilityTimer.timeout.connect(self.syncMode);self.visibilityTimer.start(180)
  self.tray.setContextMenu(self.menu);self.tray.setToolTip('Blueprint Pulse  ·  等待任务');self.tray.show()
  self.tray.activated.connect(self.clicked)
  self.worker=Monitor();self.worker.updated.connect(self.receive);self.worker.start()
  app.aboutToQuit.connect(self.stop)
 def stop(self):
  self.tray.hide();self.worker.requestInterruption();self.worker.wait()
 def clicked(self,reason):
  if reason==QSystemTrayIcon.Trigger:self.menu.popup(QCursor.pos())
 def toggle(self,f,v):
  setattr(self,f,v)
  if f=='hideTitles':self.cfg.setValue('privacy',v)
  self.receive(self.latest)
 def syncMode(self):
  if (base/'pulse.stop').exists():
   (base/'pulse.stop').unlink(missing_ok=True);app.quit();return
  try:
   z,opacity,dx,dy=map(int,(base/'pulse.cfg').read_text(encoding='utf-8-sig').strip().split(','))
   if (self.zoom,self.alpha,self.dx,self.dy)!=(z/100,opacity/100,dx,dy):
    self.zoom=z/100;self.alpha=opacity/100;self.dx=dx;self.dy=dy;self.layoutRows();self.setWindowOpacity(self.alpha);self.update()
  except Exception:pass
  if self.menu.isVisible():return
  blocked=(base/'pulse.desktop').exists() and not onDesktop()
  if blocked!=self.blocked:
   self.blocked=blocked;self.receive(self.latest)
 def done(self):
  if self.windowOpacity()<.02:self.hide();self.anim.stop();self.rows=[]
 def clearDone(self):
  self.cleared=time.time();self.cfg.setValue('clearedAt',str(self.cleared));self.cfg.sync()
  self.receive(self.latest)
 def rowAt(self,e):
  y=e.position().y()/self.zoom
  if self.mini or y<49:return None
  i=int((y-49)//76)+self.offset
  return self.rows[i] if i<len(self.rows) else None
 def mouseMoveEvent(self,e):
  j=self.rowAt(e)
  self.setCursor(Qt.PointingHandCursor if j or self.mini else Qt.ArrowCursor)
  tip='单击折叠或展开'
  if j:
   if j.name=='Codex':tip='打开 Codex 会话 · Shift 点击打开工作目录'
   elif j.name=='Antigravity':tip='打开 Antigravity 客户端 · Shift 点击打开工作目录'
   else:tip='打开对应工作区'
  self.setToolTip(tip)
 def jump(self,j,folder=False):
  if not folder and j.name=='Codex' and re.fullmatch(r'[a-fA-F0-9-]{36}',j.key):
   try:os.startfile('codex://threads/'+j.key);return
   except OSError:pass
  if not folder and j.name=='Antigravity':
   if openAntigravity():return
  if j.cwd and re.match(r'^[a-zA-Z]:[\\/]',j.cwd) and Path(j.cwd).is_dir():
   QDesktopServices.openUrl(QUrl.fromLocalFile(str(Path(j.cwd).resolve())));return
  self.tray.showMessage('Blueprint Pulse','该任务未记录可打开的工作目录，尝试打开对应应用。')
  name=j.name.split(' · ')[0]
  for root in [home/'Desktop',Path(os.environ['PUBLIC'])/'Desktop']:
   link=root/({'DSH':'DeepSeek Harness','Kimi Code':'Kimi Code'}.get(name,name)+'.lnk')
   if link.is_file():os.startfile(str(link));return
 def mousePressEvent(self,e):
  if e.button()==Qt.RightButton:self.menu.popup(e.globalPosition().toPoint())
  elif e.button()==Qt.LeftButton:
   j=self.rowAt(e)
   if j:self.jump(j,bool(e.modifiers()&Qt.ShiftModifier))
   else:self.menu.actions()[1].toggle()
 def wheelEvent(self,e):
  self.offset=max(0,min(len(self.rows)-self.cap,self.offset+(1 if e.angleDelta().y()<0 else -1)));self.update()
 def layoutRows(self):
  rect=app.primaryScreen().availableGeometry()
  self.cap=max(1,min(6,(rect.height()-156)//76))
  self.offset=max(0,min(self.offset,len(self.rows)-self.cap))
  w=234 if self.mini else 344
  self.resize(round(w*self.zoom),round((56 if self.mini else 56+76*min(self.cap,len(self.rows)))*self.zoom))
  self.move(max(0,min(rect.right()-self.width(),rect.right()-self.width()-17+self.dx)),max(0,min(rect.bottom()-self.height(),rect.top()+54+self.dy)))
 def transitions(self,rows):
  # Track changes while hidden so showing the window never replays them.
  now=time.monotonic()
  current={identity(j):j.state for j in rows}
  previous=self.previous
  self.previous=current
  if self.blocked or self.silent:
   self.motion.clear()
   return
  self.motion={k:v for k,v in self.motion.items() if k in current and current[k]==v[0]}
  for j in rows:
   key=identity(j)
   if previous is not None and previous.get(key)==j.state:continue
   if j.end and j.state!='已完成':continue
   if previous is None and time.time()-(j.end or j.start)>3:continue
   self.motion[key]=(j.state,now)

 def animate(self):
  now=time.monotonic()
  self.motion={k:v for k,v in self.motion.items() if now-v[1]<self.motionDuration}
  self.setCadence()
  self.update()

 def setCadence(self):
  period=16 if self.motion else 48 if not self.mini and any(not j.end for j in self.rows) else 1000
  if self.anim.interval()!=period or not self.anim.isActive():self.anim.start(period)

 def receive(self,rows):
  rows=[j for j in rows if not (j.state=='已完成' and j.end and j.end<=self.cleared)]
  self.transitions(rows)
  self.clearAct.setEnabled(any(j.state=='已完成' for j in rows))
  self.latest=rows
  self.tray.setToolTip('Blueprint Pulse  ·  '+(str(len(rows))+' 项任务' if rows else '等待任务'))
  if self.blocked:
   self.fade.stop();self.hide();self.anim.stop();return
  if not rows or self.silent:
   if self.isVisible() and self.fade.endValue()!=0.0:
    self.fade.stop();self.fade.setStartValue(self.windowOpacity());self.fade.setEndValue(0.0);self.fade.start()
   if self.silent:self.rows=rows
   return
  self.rows=rows;self.layoutRows()
  if not self.isVisible() or self.fade.endValue()==0.0:
   self.fade.stop();self.setWindowOpacity(0);self.show();self.fade.setStartValue(0.0);self.fade.setEndValue(self.alpha);self.fade.start()
  self.setCadence()
  self.update()
 def accent(self,p,x,y,color,progress,complete):
  amount=math.sin(math.pi*progress)**.7
  radius=13+18*smooth(progress)
  glow=QRadialGradient(x,y,radius)
  glow.setColorAt(0,ink(color,int(90*amount)))
  glow.setColorAt(1,ink(color,0))
  p.setPen(Qt.NoPen);p.setBrush(glow)
  p.drawEllipse(QPointF(x,y),radius,radius)
  r=(7 if complete else 15)+12*smooth(progress)
  p.setPen(pen(ink(color,int(148*amount)),1.25));p.setBrush(Qt.NoBrush)
  p.drawEllipse(QPointF(x,y),r,r)

 def check(self,p,x,y,progress):
  # Draw the two segments in sequence, with a short spring at the tip.
  amount=smooth(progress/.54)
  scale=1+.23*math.sin(math.pi*smooth((progress-.28)/.55))
  a=QPointF(x-4*scale,y);b=QPointF(x-scale,y+3*scale);c=QPointF(x+5*scale,y-4*scale)
  if amount<.32:p.drawLine(a,a+(b-a)*(amount/.32))
  else:
   p.drawLine(a,b)
   p.drawLine(b,b+(c-b)*((amount-.32)/.68))

 def paintEvent(self,e):
  p=QPainter(self);p.setRenderHint(QPainter.Antialiasing);p.scale(self.zoom,self.zoom);w=round(self.width()/self.zoom);h=round(self.height()/self.zoom)
  def box(x,y,b,d,r,c,border=None):
   p.setPen(pen(border,1) if border else Qt.NoPen);p.setBrush(c);p.drawRoundedRect(QRectF(x,y,b,d),r,r)
  def txt(x,y,b,s,size,col,bold=False,right=False):
   f=QFont('Microsoft YaHei UI');f.setPixelSize(size);f.setWeight(QFont.DemiBold if bold else QFont.Normal)
   p.setFont(f);p.setPen(QColor(col));p.drawText(QRectF(x,y-13,b,26),QtHigh|(Qt.AlignRight if right else Qt.AlignLeft),QFontMetrics(f).elidedText(s,Qt.ElideRight,int(b)))
  for i in range(5):box(1+i,2+i,w-2*i-2,h-2*i-2,22-i,ink('#030610',10))
  g=QLinearGradient(0,0,w,h);g.setColorAt(0,ink('#22253b',245));g.setColorAt(.55,ink('#111521',247));g.setColorAt(1,ink('#201d32',246))
  box(5,5,w-10,h-10,18,g,ink('#d6ddff',52))
  clock=time.monotonic()
  if self.mini and self.motion:
   state,start=max(self.motion.values(),key=lambda item:item[1])
   progress=max(0,min(1,(clock-start)/self.motionDuration))
   complete=state=='已完成'
   self.accent(p,30,28,'#7be4c2' if complete else '#8cdcff',progress,complete)
  stroke(p,22,28,16,QColor('#a7cbff'));txt(48,27,108,'Blueprint Pulse',13,'#f0f4ff',True)
  n=sum(not j.end for j in self.rows);num=len(self.rows)
  caption=(str(n)+' 进行中' if n else str(num)+' 已结束') if self.mini else (f'{n} 进行中    {num-n} 已结束' if n and num>n else (f'{n} 进行中' if n else f'{num} 已结束'))
  if num>self.cap and not self.mini:caption=f'{self.offset+1}–{self.offset+self.cap} / {num}   滚动查看更多'
  txt(155,28,w-178,caption,11,'#b6bfd9',False,True)
  if not self.mini:
   for i,j in enumerate(self.rows[self.offset:self.offset+self.cap]):
    y=49+i*76;now=time.time();name=j.name.split(' · ')[0]
    color={'Codex':'#8cdcff','Kimi Code':'#92aaff','DSH':'#83a3ff','Orca':'#c0abff','Antigravity':'#ffb691','Claude Code':'#ffc0a3'}.get(name,'#91d7fc')
    p.setPen(pen(ink('#b6caff',32),1));p.drawLine(22,y,w-22,y)
    cx=39;cy=y+37
    effect=self.motion.get(identity(j))
    progress=max(0,min(1,(clock-effect[1])/self.motionDuration)) if effect else 1
    p.save()
    if effect and not j.end:
     # Only the new row moves, with a small overshoot. Keep the hit box fixed.
     slide=math.exp(-8*progress)*math.cos(11*progress)
     p.translate(16*slide,0)
     p.setOpacity(.42+.58*smooth(progress/.36))
     self.accent(p,cx,cy,color,progress,False)
    box(cx-17,cy-17,34,34,12,ink(color,21))
    p.setPen(pen(QColor(color),1.7));p.setBrush(Qt.NoBrush)
    if name=='Codex':
     p.drawPolyline(QPolygonF([QPointF(cx-8,cy-5),QPointF(cx-3,cy),QPointF(cx-8,cy+5)]));p.drawLine(cx,cy+5,cx+7,cy+5)
    elif name=='Orca':
     for q in [-3,3]:p.drawEllipse(QPointF(cx+q,cy-q*.6),5.6,7)
    elif name=='Antigravity':
     p.drawPolyline(QPolygonF([QPointF(cx-8,cy+5),QPointF(cx,cy-7),QPointF(cx+8,cy+5)]));p.drawPoint(cx,cy+3)
    else:txt(cx-6,cy-1,20,name[0],17,color,True)
    txt(68,y+19,166,j.name,13,color,True)
    status=j.state if j.end or now-j.last<180 else '等待更新'
    tone=('#7be4c2' if j.state=='已完成' else '#ffb592') if j.end else ('#c1b5ff' if status=='进行中' else '#efc38e')
    tx=w-24-13*len(status)
    txt(tx-4,y+19,w-tx-18,status,12,tone,False,True)
    x=tx-12;yy=y+19
    if effect and j.end:self.accent(p,x,yy,tone,progress,True)
    p.setPen(pen(QColor(tone),1.8));p.setBrush(Qt.NoBrush)
    if not j.end:p.drawArc(QRectF(x-5,yy-5,10,10),int(-time.monotonic()*300%360*16),3950)
    elif status=='已完成':self.check(p,x,yy,progress)
    else:p.drawEllipse(QPointF(x,yy),3,3)
    txt(68,y+40,w-91,('任务标题已隐藏' if self.hideTitles else j.title or '本地会话'),13,'#f3f5ff')
    elapsed=max(0,int((j.end or now)-j.start))
    duration=(f'{elapsed//3600}:' if elapsed>=3600 else '')+f'{elapsed//60%60:02}:{elapsed%60:02}'
    stage=('已结束' if j.end else j.stage)
    if j.count:stage+=('   ·   '+str(j.count)+(' 步' if 'Kimi' in j.name else ' 次工具调用'))
    if j.end:stage=('用时 '+duration+'   ·   ' if elapsed else '')+time.strftime('%H:%M',time.localtime(j.end))+' 结束'
    txt(68,y+60,w-166,stage,11,'#a8b4cd')
    txt(w-102,y+60,79,('%d:%02d 后隐藏'%divmod(max(0,300-int(now-j.end)),60) if j.end else duration),11,'#adb9d4',False,True)
    p.restore()
  p.end()
if __name__=='__main__':
 app=QApplication(sys.argv);app.setQuitOnLastWindowClosed(False)
 if '--preview' in sys.argv:
  ui=Pulse(True)
  for n,s,title in [('Codex','进行中','为桌面加入实时任务浮窗'),('Orca · DSH','进行中','检查应用中心的布局'),('Antigravity','已完成','优化壁纸动效')]:
   j=Job(n,n);j.begin(time.time()-148,title);j.step(n=8)
   if s!='进行中':j.finish(time.time()-25,s)
   ui.rows.append(j)
  ui.layoutRows();ui.grab().save(str(base/'sample.png'));sys.exit()
 guard=ctypes.windll.kernel32.CreateMutexW(None,False,'Local\\BluePulse_Desktop_01')
 if ctypes.windll.kernel32.GetLastError()==183:sys.exit()
 ui=Pulse();sys.exit(app.exec())