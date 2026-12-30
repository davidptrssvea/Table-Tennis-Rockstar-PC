using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Windows;
[assembly: System.Reflection.AssemblyProduct("Table Tennis for Windows")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
static partial class Entry {
 internal static string LogFile {
  get{return Path.Combine(Path.GetTempPath(),"TableTennisSetup-"+Process.GetCurrentProcess().Id+".log");}
 }
 [STAThread] public static int Main(string[] args) {
  using(var guard=new Mutex(false,@"Local\TableTennis.Offline.Install.v1")) {
   bool acquired=false;
   try{acquired=guard.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
   if(!acquired){
    if(args.Length==0)MessageBox.Show("Table Tennis setup is already running.");
    return 32;
   }
   try{
    if(args.Length==3&&(args[0]=="--install"||args[0]=="--portable")){
     var e=new Engine{LogFile=LogFile,Portable=args[0]=="--portable"};
     e.Install(args[1],args[2]);return 0;
    }
    #if !HARNESS
    if(args.Length==0||args.Length==1)return Show(args);
    #endif
    return 2;
   }catch(Exception err){
    try{File.AppendAllText(LogFile,err.ToString()+Environment.NewLine,Encoding.UTF8);}catch{}
    if(args.Length==0)MessageBox.Show(err.Message+"\n"+LogFile);
    return 1;
   }finally{guard.ReleaseMutex();}
  }
 }
}
