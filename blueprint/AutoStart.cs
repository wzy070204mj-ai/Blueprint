using System;
using System.IO;
static class AutoStart{
 const string name="Blueprint";
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Blueprint.lnk");
 static dynamic Folder(){
  dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
  service.Connect();
  return service.GetFolder("\\");
 }
 static dynamic Existing(){
  try{
   dynamic task=Folder().GetTask(name);
   if(string.Equals(task.Definition.Actions.Item(1).Path,Path.Combine(root,"BlueprintStart.exe"),StringComparison.OrdinalIgnoreCase))return task;
  }catch{}
  return null;
 }
 public static bool Enabled(){
  if(File.Exists(link))return true;
  dynamic task=Existing();
  return task!=null&&task.Enabled;
 }
 public static void Set(bool enabled){
  dynamic task=Existing();
  if(task!=null){
   task.Enabled=enabled;
   if(File.Exists(link))File.Delete(link);
   return;
  }
  if(!enabled){if(File.Exists(link))File.Delete(link);return;}
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic sc=shell.CreateShortcut(link);
  sc.TargetPath=Path.Combine(root,"BlueprintStart.exe");
  sc.WorkingDirectory=root;
  sc.Save();
 }
}
