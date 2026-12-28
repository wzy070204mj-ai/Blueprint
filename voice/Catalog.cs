using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32;
class Client {
 public string Id,Name,PathName;
 public bool Agent;
 public static string Root=AppDomain.CurrentDomain.BaseDirectory;
 public static string Config(string f){return Path.Combine(Root,"Config",f);}
 static string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 static string programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
 static string common=Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
 public Client(string id,string name,string path,bool agent=false){Id=id;Name=name;PathName=path;Agent=agent;}
 public const string appId="OpenAI.Codex_2p2nqsd0c76g0!App";
 public static bool LocalApp(string p){
  return !string.IsNullOrWhiteSpace(p)&&Path.IsPathRooted(p)&&!p.StartsWith(@"\\")&&p.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(p)&&!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"(?i)^(chrome(_proxy)?|msedge(_proxy)?|firefox|brave|opera|explorer|cmd|pwsh|powershell|wscript|mshta|uninstall|rundll32|setup)\.exe$");
 }
 public static Client[] Available(){
  var list=new List<Client>();
  Action<string,string,bool,string[]> add=(id,title,agent,paths)=>{
   foreach(string path in paths){
    if(string.IsNullOrWhiteSpace(path))continue;
    var f=path.StartsWith("@")?Path.Combine(desk,path.Substring(1)):Path.IsPathRooted(path)?path:Path.Combine(local,path);
    if(LocalApp(f)){
     list.Add(new Client(id,title,f,agent));return;
    }
   }
  };
  if(Directory.Exists(Path.Combine(local,@"Packages\OpenAI.Codex_2p2nqsd0c76g0"))||File.Exists(Path.Combine(desk,"ChatGPT.lnk")))list.Add(new Client("ChatGPT","ChatGPT","ChatGPT.exe"));
  add("Gemini","Gemini",false,new[]{@"Google\Gemini\Gemini.exe"});
  add("Kimi","Kimi",false,new[]{@"@Kimi\Kimi.exe",@"Kimi\Kimi.exe",@"Programs\Kimi\Kimi.exe"});
  add("千问","千问",false,new[]{@"Programs\QianwenApp\qianwen.exe"});
  add("DeepSeek","DeepSeek Harness",true,new[]{@"Programs\DeepSeek Harness\DeepSeek Harness.exe"});
  add("MiniMax","MiniMax Code",true,new[]{@"@MiniMax Code\MiniMax Code.exe",@"Programs\MiniMax Code\MiniMax Code.exe",@"MiniMax\MiniMax Code.exe"});
  add("KimiCode","Kimi Code",true,new[]{@"@Kimi Code\Kimi Code.exe",@"Programs\Kimi Code\Kimi Code.exe"});
  add("Orca","Orca",true,new[]{@"Programs\orca\Orca.exe"});
  add("Antigravity","Antigravity",true,new[]{@"Programs\antigravity\Antigravity.exe"});
  add("GitHubCopilot","GitHub Copilot",true,new[]{@"Programs\GitHub Copilot\github.exe"});
  add("Claude","Claude",false,new[]{@"AnthropicClaude\claude.exe",@"Programs\Claude\Claude.exe"});
  add("Doubao","豆包",false,new[]{@"Doubao\Application\Doubao.exe",@"Programs\Doubao\Doubao.exe"});
  add("MiniMaxChat","MiniMax",false,new[]{@"Programs\MiniMax\MiniMax.exe",@"@MiniMax\MiniMax.exe"});
  string bound=File.Exists(Config("glm.path"))?File.ReadAllText(Config("glm.path")).Trim():"";
  add("GLM","GLM · 智谱清言",false,new[]{bound,@"Programs\ChatGLM\ChatGLM.exe",@"Programs\智谱清言\智谱清言.exe",@"@智谱清言\智谱清言.exe",@"Programs\Z.ai\Z.ai.exe",@"Programs\AutoGLM\AutoGLM.exe"});
  var known=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"智谱清言","GLM"},{"ChatGLM","GLM"},{"GLM","GLM"},{"AutoGLM","GLM"},{"Z.ai","GLM"},{"豆包","Doubao"},{"腾讯元宝","Yuanbao"},{"Claude","Claude"},{"MiniMax Code","MiniMax"},{"MiniMax","MiniMaxChat"},{"DeepSeek Harness","DeepSeek"},{"Kimi","Kimi"},{"Gemini","Gemini"},{"千问","千问"},{"Kimi Code","KimiCode"},{"Orca","Orca"},{"Antigravity","Antigravity"},{"Cursor","Cursor"},{"Trae","Trae"},{"WorkBuddy","WorkBuddy"},{"CodeBuddy","CodeBuddy"},{"Qoder","Qoder"},{"Cherry Studio","CherryStudio"},{"LM Studio","LMStudio"},{"Ollama","Ollama"}};
  try{
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   foreach(string folder in new[]{desk,programs,common,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)}){
    if(!Directory.Exists(folder))continue;
    foreach(string link in Directory.EnumerateFiles(folder,"*.lnk",folder==desk||folder.EndsWith("Desktop")?SearchOption.TopDirectoryOnly:SearchOption.AllDirectories)){
     string title=Path.GetFileNameWithoutExtension(link),id;
     if(!known.TryGetValue(title,out id)||list.Any(c=>c.Id==id))continue;
     try{
      dynamic sc=shell.CreateShortcut(link);string target=sc.TargetPath;
      if(String.IsNullOrEmpty(target)||!String.IsNullOrWhiteSpace((string)sc.Arguments)||System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(target),@"(?i)^(chrome|msedge|firefox|brave|explorer|cmd|powershell|wscript|mshta|uninstall|rundll32)\.exe$"))continue;
      add(id,id=="GLM"?"GLM · "+title:title,new[]{"DeepSeek","MiniMax","Orca","KimiCode","Antigravity","Cursor","Trae","WorkBuddy","CodeBuddy","Qoder"}.Contains(id),new[]{target});
     }catch{}
    }
   }
  }catch{}
  return list.ToArray();
 }
 public bool Matches(string path){
  if(Id=="ChatGPT")return path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0&&path.EndsWith(@"_2p2nqsd0c76g0\app\ChatGPT.exe",StringComparison.OrdinalIgnoreCase);
  return string.Equals(path,PathName,StringComparison.OrdinalIgnoreCase)||(path.StartsWith(Path.GetDirectoryName(PathName)+@"\",StringComparison.OrdinalIgnoreCase)&&string.Equals(Path.GetFileName(path),Path.GetFileName(PathName),StringComparison.OrdinalIgnoreCase));
 }
 public void Launch(){
  if(Id=="ChatGPT"){Process.Start("explorer.exe","shell:AppsFolder\\"+appId);return;}
  Process.Start(new ProcessStartInfo(PathName){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(PathName)});
 }
 public static void Open(string id,bool voice){
  Process.Start(new ProcessStartInfo(Path.Combine(Root,"BlueVoice.exe"),id+(voice?" voice":" open")){WorkingDirectory=Root,UseShellExecute=false});
 }
}

