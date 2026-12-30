using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using P=System.IO.Path;
using Forms=System.Windows.Forms;

static partial class Entry {
 public static int Show(string[] args) {
  var app=new Application();
  var ui=new PanelUI(args.Length==1?args[0]:null);
  return app.Run(ui.window);
 }
}
public class PanelUI {
 public readonly Window window;
 TextBox iso,folder;Button go,pick,browse,log;TextBlock note,status,pct;Border fill;CheckBox link,menu,portable;TextBlock hint;
 bool busy,ready;
 string target;
 T Find<T>(string s)where T:class{return (T)window.FindName(s);}
 public PanelUI(string path) {
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))window=(Window)XamlReader.Load(s);
  window.Height=Math.Min(window.Height,SystemParameters.WorkArea.Height-12);
  window.Width=Math.Min(window.Width,SystemParameters.WorkArea.Width-12);
  iso=Find<TextBox>("iso");folder=Find<TextBox>("folder");go=Find<Button>("go");pick=Find<Button>("pick");browse=Find<Button>("browse");log=Find<Button>("log");status=Find<TextBlock>("status");pct=Find<TextBlock>("pct");note=Find<TextBlock>("note");fill=Find<Border>("fill");link=Find<CheckBox>("link");
  menu=Find<CheckBox>("menu");portable=Find<CheckBox>("portable");hint=Find<TextBlock>("hint");
  portable.Checked+=delegate{SwitchMode();};portable.Unchecked+=delegate{SwitchMode();};
  iso.TextChanged+=delegate{UpdateHint();};
  folder.TextChanged+=delegate{
   ActionName();
   try{
    if(File.Exists(P.Combine(folder.Text,Engine.Marker))){
     portable.IsChecked=File.Exists(P.Combine(folder.Text,"portable.txt"));
     string found=Engine.Config(folder.Text);
     if(File.Exists(found))iso.Text=found;
    }
   }catch(IOException){}
  };
  folder.Text=Engine.Default;
  iso.Text=path??Engine.FindDisc();
  iso.ToolTip=iso.Text;iso.TextChanged+=delegate{iso.ToolTip=iso.Text;};
  if(iso.Text!="")status.Text="ISO found. Check both paths before continuing.";
  pick.Click+=delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Title="Select your Table Tennis disc image",Filter="Xbox 360 (*.iso)|*.iso",CheckFileExists=true};
   if(d.ShowDialog(window)==true)iso.Text=d.FileName;
  };
  browse.Click+=delegate{
   using(var d=new Forms.FolderBrowserDialog{Description="Select an empty folder or an existing Table Tennis 2.0 installation.",ShowNewFolderButton=true}) {
    if(Directory.Exists(folder.Text))d.SelectedPath=folder.Text;
    if(d.ShowDialog()==Forms.DialogResult.OK)folder.Text=d.SelectedPath;
   }
  };
  window.PreviewDragOver+=delegate(object o,DragEventArgs e){
   e.Effects=(!busy&&!ready&&e.Data.GetDataPresent(DataFormats.FileDrop))?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
  };
  window.PreviewDrop+=delegate(object o,DragEventArgs e){
   if(busy||ready)return;
   var f=e.Data.GetData(DataFormats.FileDrop)as string[];
   if(f!=null&&f.Length==1&&f[0].EndsWith(".iso",StringComparison.OrdinalIgnoreCase))iso.Text=f[0];
   else status.Text="Drop one ISO file here.";
   e.Handled=true;
  };
  go.Click+=delegate{Start();};
  log.Click+=delegate{
   try{Process.Start(new ProcessStartInfo(P.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+Entry.LogFile+"\""){UseShellExecute=false});}catch(Exception ex){ShowError(ex);}
  };
  window.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e){
   if(busy){e.Cancel=true;note.Text="Setup is running. You can minimize this window.";}
  };
 }
 void ActionName(){
  try {go.Content=File.Exists(P.Combine(folder.Text,Engine.Marker))?"Verify / repair":"Install";}catch{go.Content="Install";}
 }
 void ShowError(Exception ex) {
  status.Foreground=Brushes.LightSalmon;
  status.Text=ex.Message.Length<163?ex.Message:ex.Message.Substring(0,160)+"…";
  status.ToolTip=ex.Message;
 }
 void Enable(bool value){iso.IsEnabled=folder.IsEnabled=browse.IsEnabled=pick.IsEnabled=go.IsEnabled=portable.IsEnabled=value;link.IsEnabled=menu.IsEnabled=value&&portable.IsChecked!=true;}
 public void Update(int n,string s){
  fill.Width=Math.Max(0,Math.Min(710,n*7.1));
  status.Text=s;pct.Text=n+" %";
 }
 bool prevDesktop=false,prevMenu=true;
 void SwitchMode(){
  bool copy=portable.IsChecked==true;
  if(copy){prevDesktop=link.IsChecked==true;prevMenu=menu.IsChecked==true;}
  link.IsEnabled=menu.IsEnabled=!copy;
  link.IsChecked=!copy&&prevDesktop;
  menu.IsChecked=!copy&&prevMenu;
  string portablePath=PathGuess();
  if(copy&&folder.Text==Engine.Default)folder.Text=portablePath;
  else if(!copy&&folder.Text==portablePath)folder.Text=Engine.Default;
  UpdateHint();
 }
 string PathGuess(){return P.Combine(AppDomain.CurrentDomain.BaseDirectory,"Table Tennis Portable");}
 void UpdateHint(){
  bool copy=portable.IsChecked==true;
  string extra="full size of the ISO";
  try{if(File.Exists(iso.Text))extra=(new FileInfo(iso.Text).Length/1e9).ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+" GB";}catch{}
  hint.Text=copy?"Your ISO will be copied into the game folder ("+extra+"). No shortcuts will be created.":"Standard setup uses your ISO in its current location.";
 }
 public string[] MakeLinks(string dest,string desktop,string programs){
  if(portable.IsChecked==true)return new string[0];
  return Shortcuts.Create(dest,link.IsChecked==true,menu.IsChecked==true,desktop,programs);
 }
 async void Start(){
  if(ready) {
   try {
    string exe=P.GetFullPath(P.Combine(target,Engine.Launcher));
    Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=P.GetDirectoryName(exe)});
    window.Close();
   }catch(Exception err){ShowError(err);}
   return;
  }
  if(String.IsNullOrWhiteSpace(iso.Text)){pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(String.IsNullOrWhiteSpace(iso.Text))return;}
  if(busy)return;
  string file=iso.Text,dir=folder.Text;
  status.Foreground=Brushes.White;status.ToolTip=null;
  busy=true;Enable(false);
  go.Content="Working…";note.Text="You can minimize this window.";
  try {
   target=P.GetFullPath(dir.Trim().Trim('"'));
   var eng=new Engine{LogFile=Entry.LogFile,Portable=portable.IsChecked==true};
   eng.Progress=(n,t)=>window.Dispatcher.BeginInvoke(new Action(()=>Update(n,t)));
   await Task.Run(()=>eng.Install(file,dir));
   ready=true;go.Content="Open launcher";note.Text="Keep your ISO in this location to play.";
   if(eng.Portable)note.Text="Move the whole game folder to take it with you.";
   else {
    var failed=MakeLinks(target,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.Programs));
    if(failed.Length>0){
     status.Text="Ready to play. A shortcut could not be created.";
     status.ToolTip=String.Join(Environment.NewLine,failed);
     try{File.AppendAllLines(Entry.LogFile,failed);}catch(IOException){}
    }else if(menu.IsChecked==true||link.IsChecked==true)status.Text="Ready to play. Your shortcuts have been verified.";
   }
  } catch(Exception ex) {
   try{File.AppendAllText(Entry.LogFile,ex.ToString()+Environment.NewLine,Engine.Utf);}catch{}
   ShowError(ex);note.Text="Check your selections and try again.";pct.Text="";fill.Width=0;Enable(true);ActionName();
  } finally {busy=false;go.IsEnabled=true;log.Visibility=File.Exists(Entry.LogFile)?Visibility.Visible:Visibility.Collapsed;}
 }
}
