using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Controls.Primitives;
using System.Text;
using System.Linq;
[assembly: System.Reflection.AssemblyProduct("Table Tennis Local Launcher")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]
namespace TableTennisLauncher {
 public partial class MainWindow : Window {
    [STAThread] public static int Main(string[] args){
        using(var mutex=new System.Threading.Mutex(false,"Local\\TableTennisTimingWindow")){
            if(!mutex.WaitOne(0)){MessageBox.Show("Table Tennis is already running.");return 1;}
            try{
                var app=new Application();
                if(args.Length!=1||args[0]!="--direct-play")return app.Run(new MainWindow());
                // Use the ordinary DPI, disc and profile handling without showing the menu.
                var session=new MainWindow(true);
                var info=session.GameInfo();
                session.WriteTiming();
                using(var child=Process.Start(info)){
                    child.WaitForExit();
                    return child.ExitCode;
                }
            }catch(Exception ex){
                MessageBox.Show(ex.Message,"Table Tennis",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }finally{mutex.ReleaseMutex();}
        }
    }
    Process game;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
    bool Running{get{return game!=null && !game.HasExited;}}
    public MainWindow():this(false){}
    MainWindow(bool direct){
        ReadPrefs();
        if(direct)return;
        SveaTitleBar.Attach(this);
        BuildHome();
        MakePanel();
        SyncButtons();
        timer.Tick+=(s,e)=>Tick();
        Closing+=(s,e)=>{if(Running){MessageBox.Show(this,"Exit the game with Esc first. You can minimize the launcher during a match.",Title);e.Cancel=true;}};
    }
    void Status(string msg){T("Status").Text=msg;if(live!=null)live.Text=msg;}
    void WriteTiming(){
        File.WriteAllText(Path.Combine(dist,"timing.txt"),cap+" "+mode+" 0 0\n",Encoding.ASCII);
    }
    bool WriteControl(){
        try{
            WriteTiming();
            return true;
        }catch(Exception e){Status("Could not update timing");MessageBox.Show(this,e.Message,Title);return false;}
    }
    void LaunchGame(){
        if(Running)return;
        try{
            var info=GameInfo();SavePrefs();if(!WriteControl())return;
            game=Process.Start(info);SyncButtons();Status("Starting …");timer.Start();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,Title);}
    }
    static double Num(string[] row,int k){return double.Parse(row[k],CultureInfo.InvariantCulture);}
    string Stats(){
        using(var f=new FileStream(Path.Combine(dist,"timing.csv"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
            f.Position=Math.Max(0,f.Length-52000);
            var rows=new StreamReader(f).ReadToEnd().Split('\n').Skip(1).Select(l=>l.Split(',')).Where(r=>r.Length==19).ToArray();
            int last=rows.Length-1;
            if(last<5)return "Waiting for data";
            var b=rows[last];
            if(Math.Abs(Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency-Num(b,0)/1e9)>1.5)return "Waiting for match clock";
            if(b[3]!="1"||b[4]!="0")return "Outside a match   ·   60 FPS";
            if(b[5]!="1"||Num(b,9)!=1)return "Waiting for a match";
            var recent=rows[last-1];double span=0,firstMatch=0,firstSwap=0;
            for(int i=last-1;i>0;i--){
                var p=rows[i];var q=rows[i+1];
                var diff=Num(q,6)-Num(p,6);
                if(!p.Skip(1).Take(5).SequenceEqual(b.Skip(1).Take(5))||Num(p,9)!=1||diff<=0||diff>=.06||Num(q,10)-Num(p,10)!=1)break;
                span=(Num(recent,0)-Num(p,0))/1e9;
                firstMatch=Num(q,6);firstSwap=Num(p,11);
                if(span>=1.2)break;
            }
            if(span>=.5)return string.Format("Target {0}   ·   {1:F1} FPS   ·   Match speed {2:F1}%",b[1],(Num(recent,11)-firstSwap)/span,(Num(b,6)-firstMatch)/span*100);
            return "Reading match data …";
        }
    }
    void Tick(){
        if(!Running){timer.Stop();if(game!=null)game.Dispose();game=null;ReadPrefs();SyncButtons();Status("Game closed");return;}
        try{Status(Stats());}catch(IOException){Status("Waiting for data");}catch(FormatException){Status("Reading match data …");}
    }
 }
}

internal static class SveaTitleBar
{
    // Windows uses COLORREF (BGR). Keep native system buttons and hit testing.
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(System.IntPtr hwnd, int attribute, ref int value, int bytes);
    public static int LastResult = int.MinValue;
    public static void Apply(System.IntPtr hwnd, bool contrast)
    {
        if (hwnd == System.IntPtr.Zero) return;
        try {
            int dark = contrast ? 0 : 1;
            int caption = contrast ? -1 : 0x140502;
            int text = contrast ? -1 : 0xFFFAF8;
            int border = contrast ? -1 : 0x543C26;
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
            LastResult = DwmSetWindowAttribute(hwnd, 35, ref caption, 4)
                       | DwmSetWindowAttribute(hwnd, 36, ref text, 4)
                       | DwmSetWindowAttribute(hwnd, 34, ref border, 4);
        } catch (System.DllNotFoundException) {
        } catch (System.EntryPointNotFoundException) {}
    }
    internal static void Attach(System.Windows.Window window)
    {
        System.Action update = delegate {
            Apply(new System.Windows.Interop.WindowInteropHelper(window).Handle,
                  System.Windows.SystemParameters.HighContrast);
        };
        System.ComponentModel.PropertyChangedEventHandler changed = delegate(object sender, System.ComponentModel.PropertyChangedEventArgs e) {
            if (e.PropertyName == "HighContrast") update();
        };
        window.SourceInitialized += delegate {
            update();
            System.Windows.SystemParameters.StaticPropertyChanged += changed;
        };
        window.Closed += delegate { System.Windows.SystemParameters.StaticPropertyChanged -= changed; };
    }
}
