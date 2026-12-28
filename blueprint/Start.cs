using System.Reflection;
[assembly:AssemblyTitle("Blueprint")]
[assembly:AssemblyProduct("Blueprint")]
[assembly:AssemblyDescription("Blueprint 登录启动")]
class Login {
 [System.STAThread] static int Main(){return BlueprintStartup.Start();}
}
