using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Runtime.InteropServices;
using P=System.IO.Path;

static class Disc {
 static byte[] Read(FileStream f,long at,int n) {
  if(at<0||n<=0||at>f.Length-n)throw new InvalidDataException();
  byte[] a=new byte[n]; f.Position=at;
  int i=0,k;while(i<n && (k=f.Read(a,i,n-i))>0)i+=k;
  if(i!=n)throw new InvalidDataException();return a;
 }
 static string Input(FileStream f,long origin,byte[] desc,string path,int limit) {
  uint sector=BitConverter.ToUInt32(desc,20),len=BitConverter.ToUInt32(desc,24);
  string[] parts=path.Split('/');
  for(int j=0;j<parts.Length;j++) {
   if(len==0||len>64*1024*1024)throw new InvalidDataException();
   byte[] dir=Read(f,origin+sector*2048L,(int)len);
   HashSet<int> seen=new HashSet<int>();
   for(int pos=0;;) {
    if(!seen.Add(pos)||pos+14>dir.Length)throw new InvalidDataException();
    int n=dir[pos+13];if(n==0||pos+14+n>dir.Length)throw new InvalidDataException();
    int cmp=string.Compare(parts[j],Encoding.ASCII.GetString(dir,pos+14,n),StringComparison.OrdinalIgnoreCase);
    if(cmp==0) {
     if(((dir[pos+12]&16)!=0)!=(j+1<parts.Length))throw new InvalidDataException();
     sector=BitConverter.ToUInt32(dir,pos+4);len=BitConverter.ToUInt32(dir,pos+8);break;
    }
    pos=4*BitConverter.ToUInt16(dir,pos+(cmp<0?0:2));
    if(pos==0)throw new InvalidDataException();
   }
  }
  if(len>limit)throw new InvalidDataException();
  using(var s=new MemoryStream(Read(f,origin+sector*2048L,(int)len)))return Engine.Hash(s);
 }
 internal static void Verify(string iso) {
  if(!File.Exists(iso)||!String.Equals(P.GetExtension(iso),".iso",StringComparison.OrdinalIgnoreCase))throw new IOException("Select your own Xbox 360 Table Tennis ISO.");
  try {
   using(var f=new FileStream(iso,FileMode.Open,FileAccess.Read,FileShare.Read)) {
    foreach(long origin in new long[]{0,0xFD90000,0x2080000}) {
     if(origin+33*2048>f.Length)continue;
     var desc=Read(f,origin+32*2048,2048);
     const string magic="MICROSOFT*XBOX*MEDIA";
     if(Encoding.ASCII.GetString(desc,0,20)!=magic||Encoding.ASCII.GetString(desc,2028,20)!=magic)continue;
     if(Input(f,origin,desc,"default.xex",16<<20)=="04a98280c688ae4208ae20e2983dbe2aa094b943d935509035efe1931a7679b8" &&
        Input(f,origin,desc,"assets/resource/flash/flash.rpf",32<<20)=="2dd3b2e2141caf554a63b0791271ab256b9597238f3685ca9569776fb80e28bc")return;
     break;
    }
   }
   throw new InvalidDataException();
  } catch(InvalidDataException){throw new IOException("Unrecognized disc. Select an unmodified US or European Table Tennis ISO (545407DF).");}
 }
}
class Engine {
 internal const string Marker=".tabletennis-local-v1", Launcher="Table Tennis.exe", PortableDisc="Disc/TableTennis.iso";
 internal bool Portable;
 internal static readonly string[] Guest={"dist/tabletennis.exe","dist/assets/resource/flash/flash.rpf","dist/assets/resource/flash/fr/flash.rpf","dist/assets/resource/flash/de/flash.rpf","dist/assets/resource/flash/es/flash.rpf","dist/assets/resource/flash/it/flash.rpf"};
 internal static readonly Encoding Utf=new UTF8Encoding(false);
 internal static readonly string Default=P.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Table Tennis 2");
 public static string Hash(Stream s){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
 static string Digest(string f){using(var s=File.OpenRead(f))return Hash(s);}
 internal static string Config(string folder) {
  try{if(File.Exists(P.Combine(folder,"portable.txt")))return P.GetFullPath(P.Combine(folder,PortableDisc));return File.ReadLines(P.Combine(folder,"dist","settings.ini")).First(s=>s.StartsWith("iso_path=",StringComparison.OrdinalIgnoreCase)).Substring(9).Trim();}catch{return "";}
 }
 internal static string FindDisc() {
  string dir=AppDomain.CurrentDomain.BaseDirectory;
  foreach(string folder in new[]{Default,dir,P.GetFullPath(P.Combine(dir,"..")),P.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TableTennisPC")}) {
   string iso=Config(folder);if(P.IsPathRooted(iso)&&!iso.StartsWith(@"\\")&&File.Exists(iso))return iso;
  }
  try{var a=Directory.EnumerateFiles(dir,"*.iso").Take(2).ToArray();if(a.Length==1)return a[0];}catch{}
  return "";
 }
 static string PathIn(string root,string relative) {
  string f=P.GetFullPath(P.Combine(root,relative.Replace('/','\\')));
  if(!f.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)||relative.Contains(":")||relative.Split('/').Any(s=>s==".."||s=="."||s.Length==0))throw new IOException("Invalid package path.");
  return f;
 }
 static void Safe(string f) {
  for(string a=f;a!=null;a=P.GetDirectoryName(a)) {
   if((Directory.Exists(a)||File.Exists(a))&&(File.GetAttributes(a)&FileAttributes.ReparsePoint)!=0)
    throw new IOException("Choose a local folder with no linked subfolders.");
  }
 }
 // Earlier kits can be upgraded in place, but their game executables
 // lack multi-controller Photo Mode and must be rebuilt from the local disc.
 static bool Compatible(string id) {
  return SameGame(id)||Earlier(id)||id=="19ce0a56197c4aec6b81194509ef5ba21150f2f002c3201ad380060b9673d1c5"||id=="34c8fdaf76400a610af8d92f015d66c0b1d18e46574ae77eecc2a2d95092edaa"
        ||id=="bd81381c562feb3972fbe34a013368592c48057fa3c64af5f28e665cf0a3defc"
        ||id=="200e03893070a8ab15c4061b1da2394a7203b650b5612f666aff6f12b10c0ae9"
        ||id=="df81110eb570cc848c761a59df9f19c59a70e82cd8959122fe2124429753b67a";
 }
 // Reuse compiled files only when their exact build kit and hashes match.
 static bool SameGame(string id) {
  return id==Catalog.Id;
 }
 static bool Earlier(string id){return id=="64bb3760652073df78b8490633f6f26dc92ad3486f81cee55a6f8d0ad2dc4c75";
 }
 static bool Reusable(string target) {
  try {
   string[] lines=File.ReadAllLines(P.Combine(target,Marker));
   if(lines.Length!=Guest.Length+1||!SameGame(lines[0]))return false;
   for(int i=0;i<Guest.Length;i++)if(Digest(PathIn(target,Guest[i]))!=lines[i+1])return false;
   return true;
  }catch(IOException){return false;}
 }
 static void Extract(string dest,bool light) {
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("tools.zip")){
   if(Hash(s)!=Catalog.Id)throw new IOException("The installer is damaged. Download a fresh copy.");
   s.Position=0;
   using(var zip=new ZipArchive(s,ZipArchiveMode.Read))foreach(var entry in zip.Entries) {
    if(light&&!entry.FullName.StartsWith("app/",StringComparison.Ordinal))continue;
    string f=PathIn(dest,entry.FullName);
    Directory.CreateDirectory(P.GetDirectoryName(f));
    using(var a=entry.Open())using(var b=new FileStream(f,FileMode.CreateNew,FileAccess.Write,FileShare.None))a.CopyTo(b);
   }
  }
 }
 internal Action<int,string> Progress=delegate{};
 internal string LogFile,Work;
 internal bool Reused;
 readonly object sync=new object();
 void Log(string text) {lock(sync)File.AppendAllText(LogFile,DateTime.Now.ToString("HH:mm:ss")+" "+text+Environment.NewLine,Utf);}
 void Status(int v,string t){Log(t);Progress(v,t);}
 void OnLine(object sender,DataReceivedEventArgs e) {
  if(String.IsNullOrEmpty(e.Data))return;
  try {
   string s=e.Data;Log(s);
   if(s.StartsWith("@")){
    int i=s.IndexOf(' '),v;
    if(i>1&&Int32.TryParse(s.Substring(1,i-1),out v)){
     string state=v==13?"Verifying disc":v==17?"Preparing menus in five languages":v==21?"Reading game code from your disc":v==26?"Preparing the build":v<90?"Building the game   "+s.Substring(s.LastIndexOf("  ")+2):"Finishing the build";
     Progress(v,state);
    }
   }
  } catch(IOException){}
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern uint GetShortPathName(string input, StringBuilder output, uint length);
 static string WorkBase(string parent){
  string[] options={P.GetTempPath(),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),parent};
  foreach(string raw in options){
   string dir=P.GetFullPath(raw).TrimEnd('\\');
   if(!Directory.Exists(dir)||dir.Length<3||dir.StartsWith(@"\\"))continue;
   if(dir.Length>112||dir.Any(c=>c>127)){
    var buf=new StringBuilder(512);
    uint n=GetShortPathName(dir,buf,512);
    if(n==0||n>112)continue;
    dir=buf.ToString();
   }
   if(dir.Any(c=>c>127)||dir.Length>112)continue;
   try{Safe(dir);if(new DriveInfo(P.GetPathRoot(dir)).AvailableFreeSpace>2048L*1024*1024)return dir;}catch(IOException){}
  }
  throw new IOException("Setup needs 2 GB free and a short temporary path without special characters. Try another location.");
 }
 static void CopyApp(string from,string dest){
  foreach(string name in Directory.GetFiles(from,"*",SearchOption.AllDirectories)){
   Safe(name);string outFile=PathIn(dest,name.Substring(from.Length+1).Replace('\\','/'));
   Directory.CreateDirectory(P.GetDirectoryName(outFile));
   File.Copy(name,outFile,false);
   if(Digest(name)!=Digest(outFile))throw new IOException("Could not verify the copy.");
  }
 }
 [StructLayout(LayoutKind.Sequential)]struct Memory {public uint size,usage;public ulong phys,free,a,b,c,d,e;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memory info);
 void Build(string iso) {
  var m=new Memory{size=(uint)Marshal.SizeOf(typeof(Memory))};
  int max=GlobalMemoryStatusEx(ref m)?(int)Math.Min(4UL,Math.Max(1UL,m.free/(390UL<<20))):2;
  int threads=Math.Min(max,Math.Max(1,Environment.ProcessorCount/3));
  Log("Threads "+threads);
  var pi=new ProcessStartInfo(P.Combine(Work,@"tools\py\python.exe"),"-IBuX utf8 install.py \""+iso+"\" "+threads) {
   WorkingDirectory=Work,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8};
  string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
  pi.EnvironmentVariables.Clear();
  foreach(string k in new[]{"SystemRoot","windir","SystemDrive","TEMP","TMP","USERPROFILE","LOCALAPPDATA","APPDATA","NUMBER_OF_PROCESSORS","PROCESSOR_ARCHITECTURE","OS"}) {
   string v=Environment.GetEnvironmentVariable(k);if(v!=null)pi.EnvironmentVariables[k]=v;
  }
  pi.EnvironmentVariables["PATH"]=P.Combine(win,"System32");
  using(var pr=new Process{StartInfo=pi}) {
   pr.OutputDataReceived+=OnLine;pr.ErrorDataReceived+=OnLine;
   pr.Start();pr.BeginOutputReadLine();pr.BeginErrorReadLine();pr.WaitForExit();
   if(pr.ExitCode!=0)throw new IOException("Build stopped. Check the log and retry.");
  }
 }
 void Commit(string app,string target,bool existing) {
  if(!existing){
   if(Directory.Exists(target)) {
    if(Directory.EnumerateFileSystemEntries(target).Any())throw new IOException("Folder in use. Choose an empty folder.");
    Directory.Delete(target,false);
   }
   Directory.Move(app,target);return;
  }
  var done=new Stack<string>();
  string backup=P.Combine(app,".rollback");
  var keys=Catalog.Files.Keys.Concat(Guest).Concat(new[]{"dist/timing.txt","dist/settings.ini","portable.txt",PortableDisc,Marker}).ToList();
  try{
   foreach(string key in keys) {
    string src=PathIn(app,key),outf=PathIn(target,key),prev=PathIn(backup,key);
    if(!File.Exists(src))continue;
    Safe(outf);Directory.CreateDirectory(P.GetDirectoryName(outf));
    if(File.Exists(outf)){
     if(Digest(src)==Digest(outf))continue;
     Directory.CreateDirectory(P.GetDirectoryName(prev));
     if(key==PortableDisc)throw new IOException("A disc image already exists in the destination.");
     File.Move(outf,prev);
     try{File.Move(src,outf);}catch{File.Move(prev,outf);throw;}
    }else File.Move(src,outf);
    done.Push(key);
   }
  }catch{
   try {
    foreach(string key in done) {
     string f=PathIn(target,key),prev=PathIn(backup,key);
     if(File.Exists(prev)){if(File.Exists(f))File.Delete(f);File.Move(prev,f);}else File.Delete(f);
    }
   } catch {var keep=backup;Work=null;throw new IOException("Finish recovery manually using the backup in "+keep);}
   throw;
  }
 }
 internal void Install(string discPath,string dest) {
  if(String.IsNullOrWhiteSpace(discPath))throw new IOException("Select your ISO first.");
  string iso=P.GetFullPath(discPath.Trim().Trim('"'));
  if(String.IsNullOrWhiteSpace(dest))throw new IOException("Choose an install folder.");
  string target=P.GetFullPath(dest.Trim().Trim('"')).TrimEnd('\\');
  if(target.Length<4||target.Length>148||target.StartsWith(@"\\")||target.Contains("\""))throw new IOException("Choose a shorter local path, such as the default install folder.");
  Status(1,"Verifying disc");Disc.Verify(iso);
  Safe(target);
  bool exists=Directory.Exists(target);
  bool existing=exists&&File.Exists(P.Combine(target,Marker));
  if(File.Exists(target)||(exists&&!existing&&Directory.EnumerateFileSystemEntries(target).Any()))
   throw new IOException("Choose an empty folder. Your existing game installation stays intact.");
  foreach(string k in Guest.Concat(Catalog.Files.Keys).Concat(new[]{Marker,"dist/settings.ini","dist/timing.txt","portable.txt",PortableDisc}))Safe(PathIn(target,k));
  if(existing&&!Compatible(File.ReadLines(P.Combine(target,Marker)).FirstOrDefault()))
    throw new IOException("This folder uses a different build. Choose an empty folder.");
  if(existing&&File.Exists(P.Combine(target,"portable.txt"))!=Portable) throw new IOException("Use the original installation type or select an empty folder.");
  string localDisc=PathIn(target,PortableDisc);
  bool copyIso=Portable&&!File.Exists(localDisc);
  if(Portable&&!copyIso)Disc.Verify(localDisc);
  Reused=existing&&Reusable(target);
  var parent=P.GetDirectoryName(target);
  var disk=new DriveInfo(P.GetPathRoot(target));
  long bytes=copyIso?new FileInfo(iso).Length:0;
  if(bytes>4294967295L&&String.Equals(disk.DriveFormat,"FAT32",StringComparison.OrdinalIgnoreCase))
    throw new IOException("The ISO is too large for FAT32. Choose NTFS or exFAT.");
  if(disk.AvailableFreeSpace<bytes+150L*1024*1024)throw new IOException("Insufficient space for the game and ISO.");
  Directory.CreateDirectory(parent);
  string id=".tt-"+Guid.NewGuid().ToString("N");
  string temp=P.Combine(Reused?parent:WorkBase(parent),id);
  string staging=P.Combine(parent,id+"-app");
  bool createdStage=false;
  if(Directory.Exists(temp))throw new IOException("Try again.");
  Directory.CreateDirectory(temp);Work=temp;
  try {
   Status(6,Reused?"Verifying installation":"Unpacking build tools");
   Extract(temp,Reused);
   string app=P.Combine(temp,"app");
   if(!Reused){WindowsComponents.Download(Work,Status);Build(iso);}
   Status(96,"Verifying game files");
   foreach(var f in Catalog.Files)if(Digest(PathIn(app,f.Key))!=f.Value)throw new IOException("Verification of "+f.Key+" failed.");
   if(!Reused)File.WriteAllLines(P.Combine(app,Marker),new[]{Catalog.Id}.Concat(Guest.Select(k=>Digest(PathIn(app,k)))),Utf);
   else File.WriteAllLines(P.Combine(app,Marker),new[]{Catalog.Id}.Concat(File.ReadAllLines(P.Combine(target,Marker)).Skip(1)),Utf);
   string settings=PathIn(target,"dist/settings.ini"),cfg=PathIn(app,"dist/settings.ini");
   string chosen=Portable?PortableDisc:iso;
   if(Portable)File.WriteAllText(P.Combine(app,"portable.txt"),"Table Tennis | portable v1"+Environment.NewLine,Utf);
   if(existing&&File.Exists(settings)){
    string[] old=File.ReadAllLines(settings);
    File.WriteAllLines(cfg,new[]{"iso_path="+chosen}.Concat(old.Where(x=>!x.StartsWith("iso_path=",StringComparison.OrdinalIgnoreCase))),Utf);
   }else {
    string[] defaults=File.Exists(cfg)?File.ReadAllLines(cfg):new string[0];
    File.WriteAllLines(cfg,new[]{"iso_path="+chosen}.Concat(defaults.Where(x=>!x.StartsWith("iso_path=",StringComparison.OrdinalIgnoreCase))),Utf);
   }
   string timer=PathIn(app,"dist/timing.txt");
   if(existing&&File.Exists(PathIn(target,"dist/timing.txt")))File.Delete(timer);
   else if(!File.Exists(timer))File.WriteAllText(timer,"120 1 0 0\n",Utf);
   Status(97,"Preparing your game folder");
   if(!String.Equals(P.GetPathRoot(temp),P.GetPathRoot(target),StringComparison.OrdinalIgnoreCase)){
    if(Directory.Exists(staging))throw new IOException("Choose a different folder.");
    Directory.CreateDirectory(staging);createdStage=true;CopyApp(app,staging);app=staging;
   }
   if(copyIso) {
    string copy=PathIn(app,PortableDisc);
    Status(98,"Copying your ISO to the game folder");
    Directory.CreateDirectory(P.GetDirectoryName(copy));
    File.Copy(iso,copy,false);
    if(new FileInfo(copy).Length!=bytes)throw new IOException("Could not verify ISO copy.");
    Disc.Verify(copy);
   }
   Status(99,"Saving the installation");
   Commit(app,target,existing);
  } finally {
   if(createdStage&&Work!=null&&Directory.Exists(staging)){try{Safe(staging);Directory.Delete(staging,true);}catch(IOException){Log("Could not clean "+staging);}catch(UnauthorizedAccessException){Log("Could not clean "+staging);}}
   if(Work==temp&&Directory.Exists(temp)){
    try {Safe(temp);Directory.Delete(temp,true);}catch(IOException){Log("Could not clean "+temp);}catch(UnauthorizedAccessException){Log("Could not clean "+temp);}
   }
  }
  Status(100,Reused?"Installation verified":"Ready to play");
 }
}
