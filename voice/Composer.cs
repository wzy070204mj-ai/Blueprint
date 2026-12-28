using System;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Text.RegularExpressions;
using System.Threading;
using System.Linq;
class Composer{
 [StructLayout(LayoutKind.Explicit,Size=40)]struct Key{
  [FieldOffset(0)]public uint type;
  [FieldOffset(10)]public ushort scan;
  [FieldOffset(12)]public uint flags;
 }
 [DllImport("user32.dll")]static extern uint SendInput(uint n,Key[] k,int size);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 static bool Edit(AutomationElement e){
  if(e==null)return false;
  var v=e.Current;
  if((v.ControlType!=ControlType.Edit&&!(v.ControlType==ControlType.ComboBox&&v.Name=="消息输入框"))||v.IsPassword||v.IsOffscreen||!v.IsEnabled||!v.IsKeyboardFocusable)return false;
  if(Regex.IsMatch(v.Name+" "+v.AutomationId+" "+v.HelpText,@"(?i)搜索|筛选|查找|密码|账号|邮箱|验证码|终端|文件名|地址栏|search|filter|find in|password|terminal|filename|email|address bar|username|rename|api.key|command palette"))return false;
  object p;return !e.TryGetCurrentPattern(ValuePattern.Pattern,out p)||!((ValuePattern)p).Current.IsReadOnly;
 }
 static bool Member(AutomationElement el,AutomationElement root){
  for(int i=0;i<60&&el!=null;i++,el=TreeWalker.RawViewWalker.GetParent(el))if(Automation.Compare(el,root))return true;
  return false;
 }
 static AutomationElement Pick(AutomationElement root){
  var bounds=root.Current.BoundingRectangle;
  AutomationElement best=null;int score=0;
  foreach(AutomationElement el in root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ComboBox)))){
   if(!Edit(el))continue;
   var v=el.Current;var b=v.BoundingRectangle;
   var hint=v.Name+" "+v.AutomationId+" "+v.HelpText+" "+v.ClassName;
   bool chat=Regex.IsMatch(hint,@"(?i)提问|尽管问|消息|问我|输入问题|输入指令|输入内容|输入提示|发送给|发给|说点|想聊|任务描述|问问|prompt|composer|chat.input|chat.editor|message|ask (anything|gemini|a question)|prosemirror|tiptap|lexical");
   if(!chat)continue;
   int n=(chat?4:0)+(v.HasKeyboardFocus?2:0)+(b.Top>bounds.Top+bounds.Height*.55?1:0);
   if(n>score){best=el;score=n;}else if(n==score)best=null;
  }
  return best;
 }
 public static string Clean(string s){return Regex.Replace(s,@"[\p{Cc}\u2028\u2029]+"," ").Trim();}
 public static bool Fill(Client c,IntPtr h,string text,bool manual){
  text=Clean(text);
  if(text==""||Target.GetForegroundWindow()!=h||Target.Find(c)!=h||!Target.Allowed(h))return false;
  var root=AutomationElement.FromHandle(h);
  var el=manual?AutomationElement.FocusedElement:Pick(root);
  if(!Edit(el)||!Member(el,root))return false;
  if(!manual&&!el.Current.HasKeyboardFocus){el.SetFocus();Thread.Sleep(140);}
  var actual=AutomationElement.FocusedElement;
  if(!Edit(actual)||!Automation.Compare(actual,el)||Target.GetForegroundWindow()!=h)return false;
  object obj;
  if(el.TryGetCurrentPattern(ValuePattern.Pattern,out obj)){
   var val=(ValuePattern)obj;
      var value=val.Current.Value.Trim('\uFEFF','\u200B',' ','\r','\n','\uFFFC');
   if(value!=""&&!(c.Id=="Gemini"&&value=="问问 Gemini")&&!(c.Id=="千问"&&value=="向千问提问")&&!(c.Id=="Kimi"&&value=="尽管问，或做个任务..."))return false;
  }else if(el.TryGetCurrentPattern(TextPattern.Pattern,out obj)){
   if(!string.IsNullOrWhiteSpace(((TextPattern)obj).DocumentRange.GetText(8)))return false;
  }else if(!manual)return false;
  if(new[]{16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0))return false;
  var keys=text.SelectMany(ch=>new[]{new Key{type=1,scan=ch,flags=4},new Key{type=1,scan=ch,flags=6}}).ToArray();
  if(!Automation.Compare(AutomationElement.FocusedElement,el)||Target.GetForegroundWindow()!=h)return false;
  uint sent=SendInput((uint)keys.Length,keys,40);
    if(sent!=keys.Length)return false;
  Thread.Sleep(220);
  if(el.TryGetCurrentPattern(ValuePattern.Pattern,out obj))return ((ValuePattern)obj).Current.Value.Contains(text);
  if(el.TryGetCurrentPattern(TextPattern.Pattern,out obj))return ((TextPattern)obj).DocumentRange.GetText(-1).Contains(text);
  return true;
 }
}

