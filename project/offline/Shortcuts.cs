using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using P=System.IO.Path;

// Native Windows shell links. No command file or script interpreter is required.
[ComImport,Guid("00021401-0000-0000-C000-000000000046")]
class ShellLinkObject {}
[ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW {
 void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,IntPtr data,uint flags);
 void GetIDList(out IntPtr list);
 void SetIDList(IntPtr list);
 void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int count);
 void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
 void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count);
 void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
 void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder args,int count);
 void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
 void GetHotkey(out short key);
 void SetHotkey(short key);
 void GetShowCmd(out int show);
 void SetShowCmd(int show);
 void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder icon,int count,out int index);
 void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string icon,int index);
 void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
 void Resolve(IntPtr hwnd,uint flags);
 void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
}
public static class Shortcuts {
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool Matches(string link,string exe,string work,string icon){
  var ln=(IShellLinkW)new ShellLinkObject();
  try{
   ((IPersistFile)ln).Load(link,0);
   var a=new StringBuilder(1024);var b=new StringBuilder(1024);var c=new StringBuilder(1024);var d=new StringBuilder(1024);
   int index;ln.GetPath(a,a.Capacity,IntPtr.Zero,4);ln.GetWorkingDirectory(b,b.Capacity);ln.GetArguments(c,c.Capacity);ln.GetIconLocation(d,d.Capacity,out index);
   return Same(a.ToString(),exe)&&Same(b.ToString().TrimEnd('\\'),work)&&c.Length==0&&Same(d.ToString(),icon)&&index==0;
  }catch(COMException){return false;}
  finally{Marshal.FinalReleaseComObject(ln);}
 }
 public static string Write(string target,string folder){
  string exe=P.GetFullPath(P.Combine(target,Engine.Launcher)),work=P.GetDirectoryName(exe),icon=P.Combine(work,"dist","tabletennis.ico");
  if(!File.Exists(exe)||!File.Exists(icon)||String.IsNullOrEmpty(folder)||!Directory.Exists(folder))throw new IOException("Path unavailable.");
  string name=null;
  for(int i=1;i<=50;i++){
   string candidate=P.Combine(folder,"Table Tennis 2"+(i==1?"":" ("+i+")")+".lnk");
   if(!File.Exists(candidate)&&!Directory.Exists(candidate)){name=candidate;break;}
   if(File.Exists(candidate)&&Matches(candidate,exe,work,icon))return candidate;
  }
  if(name==null)throw new IOException("No available shortcut name.");
  string scratch=P.Combine(folder,".tt-"+Guid.NewGuid().ToString("N")+".lnk");
  try{
   var ln=(IShellLinkW)new ShellLinkObject();
   try{
    ln.SetPath(exe);ln.SetWorkingDirectory(work);ln.SetArguments("");
    ln.SetDescription("Open Table Tennis for Windows");ln.SetIconLocation(icon,0);ln.SetShowCmd(1);
    ((IPersistFile)ln).Save(scratch,true);
   }finally{Marshal.FinalReleaseComObject(ln);}
   if(!Matches(scratch,exe,work,icon))throw new IOException("Could not verify shortcut.");
   File.Move(scratch,name);
   return name;
  } finally {if(File.Exists(scratch))File.Delete(scratch);}
 }
 public static string[] Create(string target,bool desktop,bool menu,string desktopDir,string programsDir){
  var errors=new List<string>();
  if(desktop)try{Write(target,desktopDir);}catch(Exception e){errors.Add("Desktop – "+e.Message);}
  if(menu)try{Write(target,programsDir);}catch(Exception e){errors.Add("Start menu – "+e.Message);}
  return errors.ToArray();
 }
}
