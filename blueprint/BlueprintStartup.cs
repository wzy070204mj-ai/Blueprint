using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
internal static class BlueprintStartup {
    static string root = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string[] keys = {"dock","clock","island","wall","pulse"};
    static readonly string[] files = {"BlueDock.exe","BlueClock.exe","BlueIsland.exe",@"Wallpaper\BlueWallpaper.exe",@"BluePulse\BluePulse.exe"};
    public static int Start() {
        bool fresh;
        using(var gate=new Mutex(true,@"Local\BlueprintStartup",out fresh)){
            if(!fresh)return 0;
            int errors=0;
            int session=Process.GetCurrentProcess().SessionId;
            var active=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var process in Process.GetProcesses()){
                using(process)try{
                    if(process.ProcessName.StartsWith("Blue",StringComparison.OrdinalIgnoreCase)&&process.SessionId==session)
                        active.Add(process.MainModule.FileName);
                }catch{}
            }
            for(int i=0;i<files.Length;i++){
                string path=Path.Combine(root,files[i]);
                string marker=Path.Combine(root,"Config",keys[i]);
                if(File.Exists(marker+".off")||active.Contains(path))continue;
                try{
                    if(File.Exists(marker+".stop"))File.Delete(marker+".stop");
                    using(var child=Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)})){}
                }catch(Exception ex){
                    errors++;
                    try{File.AppendAllText(Path.Combine(root,"startup-error.txt"),DateTime.Now+" "+files[i]+" "+ex.Message+Environment.NewLine);}catch{}
                }
            }
            return errors;
        }
    }
}
