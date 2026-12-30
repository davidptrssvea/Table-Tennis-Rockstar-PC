using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Markup;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TableTennisLauncher {
 public partial class MainWindow {
    // The test shortcut runs beside the game. The installer places the launcher one level up.
#if DIST_LAUNCHER
    static readonly string root=Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')).FullName;
#else
    static readonly string root=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
#endif
    readonly string dist=Path.Combine(root,"dist")+Path.DirectorySeparatorChar;
    static string Profile { get {return Path.Combine(root,"launcher","preferences.txt");} }
    string Ini {get{return Path.Combine(dist,"settings.ini");}}
    sealed class Output {
        internal readonly string key,label;
        internal readonly int w,h,scale;
        internal Output(string key,int w,int h,int scale){
            this.key=key;this.w=w;this.h=h;this.scale=scale;
            label=w+" × "+h;
        }
    }
    static readonly Output[] outputs={
        new Output("720p",1280,720,1), new Output("1080p",1920,1080,1),
        new Output("1440p",2560,1440,2), new Output("4k",3840,2160,3),
        new Output("2560x1080",2560,1080,2), new Output("3440x1440",3440,1440,3),
        new Output("3840x1600",3840,1600,3), new Output("3840x1080",3840,1080,2),
        new Output("5120x1440",5120,1440,3)
    };
    // ReXGlue expects logical window dimensions. SDL uses the primary display's
    // DPI, rounds each size up to pixels and centres the client in the work area.
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int left,top,right,bottom; }
    [DllImport("user32.dll")] static extern int GetDpiForSystem();
    [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint action,uint unused,out Bounds area,uint flags);
    [DllImport("user32.dll")] static extern bool AdjustWindowRectEx(ref Bounds rect,uint style,bool menu,uint extended);
    struct WindowSize {
        internal int width,height;
        internal bool fitted;
    }
    static WindowSize FitWindow(Output requested,int dpi,int availableWidth,int availableHeight){
        double factor=Math.Min(1.0,Math.Min((double)availableWidth/requested.w,(double)availableHeight/requested.h));
        int w=Math.Max(1,(int)Math.Floor(requested.w*factor*96/dpi+1e-8));
        int h=Math.Max(1,(int)Math.Floor(requested.h*factor*96/dpi+1e-8));
        return new WindowSize{width=w,height=h,fitted=factor<1};
    }
    WindowSize GameWindow(){
        int dpi;
        try{dpi=GetDpiForSystem();}
        catch(EntryPointNotFoundException){dpi=(int)Math.Round(VisualTreeHelper.GetDpi(this).PixelsPerInchX);}
        Bounds area,frame=new Bounds();
        if(!SystemParametersInfoW(48,0,out area,0)){ // SPI_GETWORKAREA
            area.right=(int)Math.Round(SystemParameters.WorkArea.Width*dpi/96);
            area.bottom=(int)Math.Round(SystemParameters.WorkArea.Height*dpi/96);
            area.left=area.top=0;
        }
        // Keep the taller title-bar side clear even with a centred client.
        if(!AdjustWindowRectEx(ref frame,0x00CF0000,false,0)){ // WS_OVERLAPPEDWINDOW
            frame.right=dpi/8;frame.bottom=dpi/3;
        }
        return FitWindow(outputs[size],dpi,area.right-area.left-2*Math.Max(-frame.left,frame.right),
                         area.bottom-area.top-2*Math.Max(-frame.top,frame.bottom));
    }
    static readonly string[] aspects={"auto","16:9","21:9","32:9"};
    static readonly string[] filters={"fsr","cas","bilinear"};
    static readonly string[] smoothing={"none","fxaa","fxaa_extreme"};
    static readonly string[] languages={"en","fr","de","es","it"};
    static readonly string[] controllers={"auto","xbox","playstation"};
    int cap=120,mode=1,size=4,scale,aspect,aa,post,language,prompts;
    bool fullscreen,showFps,loading,unsaved;
    int Scale {get{return scale==0?outputs[size].scale:scale;}}
    readonly int[] caps={30,45,50,60,90,120};
    readonly List<ComboBox> choices=new List<ComboBox>();
    Button[] modes,rates,counter;
    TextBlock detail,live,summary,displayNote;
    const string accent="#FF674A";
    static Brush Ink(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
    static int Index(string[] keys,string value,int fallback){
        int i=Array.IndexOf(keys,value);return i<0?fallback:i;
    }
    static string Flag(bool value){return value?"true":"false";}
    void ReadPrefs(){
        try{
            if(File.Exists(Profile)){
                string[] a=File.ReadAllText(Profile).Trim().Split(' ');
                int c,m,v;
                if(a.Length==3&&int.TryParse(a[0],out c)&&int.TryParse(a[1],out m)&&int.TryParse(a[2],out v)&&caps.Contains(c)&&m>=0&&m<=2&&v>=0&&v<=2&&(c<=60||m!=0)){
                    cap=c;mode=m;size=v==0?0:4;scale=v==2?1:0;
                }
            }
            ReadDisplay();
        }catch(IOException){unsaved=true;}catch(UnauthorizedAccessException){unsaved=true;}
    }
    void ReadDisplay(){
        if(!File.Exists(Ini))return;
        var lines=File.ReadAllLines(Ini);
        // Original test installs shipped a placeholder 720p INI, even for the 2560 preset.
        bool configured=lines.Any(l=>l.StartsWith("launcher_scale=",StringComparison.OrdinalIgnoreCase));
        foreach(string line in lines){
            int i=line.IndexOf('=');
            if(i<=0)continue;
            string v=line.Substring(i+1).Trim().ToLowerInvariant();
            switch(line.Substring(0,i).Trim().ToLowerInvariant()){
                case "resolution":
                    int n=Array.FindIndex(outputs,o=>o.key==v);
                    if(n>=0&&(configured||n!=0))size=n;
                    break;
                case "launcher_scale":scale=Index(new[]{"auto","1","2","3"},v,scale);break;
                case "fullscreen":fullscreen=v=="true";break;
                case "show_fps":showFps=v=="true";break;
                case "game_language":language=Index(languages,v,language);break;
                case "display_aspect":aspect=Index(aspects,v,aspect);break;
                case "button_prompts":prompts=Index(controllers,v,prompts);break;
                case "post":post=Index(filters,v,post);break;
                case "aa":aa=Index(smoothing,v,aa);break;
            }
        }
    }
    void SaveDisplay(){
        var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"resolution",outputs[size].key},{"launcher_scale",scale==0?"auto":scale.ToString()},
            {"fullscreen",Flag(fullscreen)},{"show_fps",Flag(showFps)},{"game_language",languages[language]},
            {"display_aspect",aspects[aspect]},{"button_prompts",controllers[prompts]},{"aa",smoothing[aa]},{"post",filters[post]}
        };
        var lines=new List<string>();
        foreach(string line in File.ReadAllLines(Ini)){
            int i=line.IndexOf('=');
            if(i<0||!values.ContainsKey(line.Substring(0,i).Trim()))lines.Add(line);
        }
        lines.AddRange(values.Select(kv=>kv.Key+"="+kv.Value));
        string temp=Ini+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllLines(temp,lines.ToArray(),new UTF8Encoding(false));
            File.Replace(temp,Ini,null);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void SavePrefs(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(Profile));
            if(!Running)SaveDisplay();
            File.WriteAllText(Profile,cap+" "+mode+" "+(size==0?0:Scale==1?2:1)+"\n",Encoding.ASCII);
            unsaved=false;
        }catch(IOException){unsaved=true;}catch(UnauthorizedAccessException){unsaved=true;}
        if(unsaved)Status("Could not save your settings in the game folder.");
    }
    void Changed(){
        if(loading)return;
        SyncButtons();SavePrefs();
        if(Running)WriteControl();
    }
    void AddChoice(Panel panel,string title,string[] names,Action<int> set){
        var box=new ComboBox{ItemsSource=names,Style=(Style)settingsPage.FindResource(typeof(ComboBox))};
        AutomationProperties.SetName(box,title);
        var cell=new StackPanel{Margin=new Thickness(8,0,8,13)};
        cell.Children.Add(new TextBlock{Text=title,FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
        cell.Children.Add(box);panel.Children.Add(cell);choices.Add(box);
        box.SelectionChanged+=(s,e)=>{if(!loading&&box.SelectedIndex>=0){set(box.SelectedIndex);Changed();}};
    }
    Button[] Options(Panel p,string[] names,Action<int> select){
        var buttons=new Button[names.Length];
        for(int i=0;i<names.Length;i++){
            int index=i;
            var b=new Button{Content=names[i],Style=(Style)home.FindResource("Action"),Height=40,Margin=new Thickness(4),Padding=new Thickness(8,0,8,0)};
            b.Click+=(s,e)=>{select(index);Changed();};
            p.Children.Add(b);buttons[i]=b;
        }
        return buttons;
    }
    void MakePanel(){
        using(var s=typeof(MainWindow).Assembly.GetManifestResourceStream("Display.xaml"))
            settingsPage=(FrameworkElement)XamlReader.Load(s);
        var fields=(Panel)settingsPage.FindName("Fields");
        AddChoice(fields,"Resolution",outputs.Select(o=>o.label+(o.key=="4k"?"  ·  4K":"")).ToArray(),i=>size=i);
        AddChoice(fields,"Internal resolution scale",new[]{"Auto","1×   ·   Performance","2×   ·   Quality","3×   ·   Highest quality"},i=>scale=i);
        AddChoice(fields,"Aspect ratio",new[]{"Match display","16:9","21:9","32:9"},i=>aspect=i);
        AddChoice(fields,"Anti-aliasing",new[]{"Off","FXAA","FXAA Extreme"},i=>aa=i);
        AddChoice(fields,"Upscaling and sharpening",new[]{"AMD FSR","CAS","Bilinear"},i=>post=i);
        AddChoice(fields,"Button prompts",new[]{"Auto","Xbox","PlayStation"},i=>prompts=i);
        AddChoice(fields,"Game language",new[]{"English","French","German","Spanish","Italian"},i=>language=i);
        AddChoice(fields,"Display mode",new[]{"Windowed","Fullscreen"},i=>fullscreen=i==1);
        var toggles=(Panel)settingsPage.FindName("Toggles");
        toggles.Children.Add(new TextBlock{Text="Show FPS and frame times  (F10)",FontSize=15,Width=279,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold});
        counter=Options(toggles,new[]{"Off","On"},i=>showFps=i==1);
        foreach(var b in counter)b.Width=126;
        rates=Options((Panel)settingsPage.FindName("Rates"),caps.Select(c=>c.ToString()).ToArray(),i=>{cap=caps[i];if(cap>60&&mode==0)mode=1;});
        modes=Options((Panel)settingsPage.FindName("Modes"),new[]{"Dynamic","Fixed at target FPS","Original  ·  1/60 s"},i=>mode=new[]{1,2,0}[i]);
        summary=(TextBlock)settingsPage.FindName("Summary");
        displayNote=(TextBlock)settingsPage.FindName("DisplayNote");
        detail=(TextBlock)settingsPage.FindName("Details");
        live=(TextBlock)settingsPage.FindName("Live");
        var done=(Button)settingsPage.FindName("Done");
        done.Style=(Style)home.FindResource("Action");done.Click+=(s,e)=>ShowHome();
    }
    void OpenSettings(){SyncButtons();Content=settingsPage;}
    void Highlight(Button[] buttons,int active){
        for(int i=0;i<buttons.Length;i++){
            buttons[i].Background=Ink(i==active?accent:"#292743");
            buttons[i].Foreground=Ink(i==active?"#180C0A":"#F6F6F8");
        }
    }
    void SyncButtons(){
        bool running=Running;
        loading=true;
        try{
            int[] selected={size,scale,aspect,aa,post,prompts,language,fullscreen?1:0};
            for(int i=0;i<choices.Count;i++){choices[i].SelectedIndex=selected[i];choices[i].IsEnabled=!running;}
        }finally{loading=false;}
        Highlight(rates,Array.IndexOf(caps,cap));Highlight(modes,mode==0?2:mode-1);Highlight(counter,showFps?1:0);
        modes[2].IsEnabled=cap<=60;
        foreach(var b in counter)b.IsEnabled=!running;
        summary.Text=outputs[size].label+"    ·    "+Scale+"× internal    ·    "+cap+" FPS";
        displayNote.Text=running?"Close the game to change display settings and language.":
            fullscreen?"Fullscreen uses your desktop resolution. The scale controls internal rendering.":
            GameWindow().fitted?"The window fits your desktop so the whole picture stays visible.":
            "Changes are saved automatically and take effect at launch.";
        detail.Text=mode==1?"Match timing adapts to frame rate drops. Long stalls may still slow play.":
           mode==0?"Original timing slows down below 60 FPS.":"Each frame advances the match by 1/"+cap+" s. Lower FPS slows the match.";
        if(cap>60)detail.Text+=" Select 60 FPS or less for Original.";
        UpdateProfile();
    }
    void UpdateProfile(){
        T("ProfileValue").Text=outputs[size].label+"   ·   "+cap+" FPS";
        T("Hint").Text=(mode==0?"Original":mode==1?"Dynamic":"Fixed")+"   ·   "+Scale+"× internal\n"+(Running?"Change FPS in Settings.":"Select Exhibition in the game.");
        B("Start").Content=Running?"Game running":"▶   Play";
        B("Start").IsEnabled=!Running;
        if(!Running)Status(unsaved?"Could not save all settings.":"Ready to play");
    }
    ProcessStartInfo GameInfo(){
        string iso=File.Exists(Path.Combine(root,"portable.txt"))?Path.Combine(root,"Disc","TableTennis.iso"):
            File.ReadLines(Ini).First(l=>l.StartsWith("iso_path=",StringComparison.OrdinalIgnoreCase)).Substring(9).Trim().Trim('"');
        string exe=Path.Combine(dist,"tabletennis.exe");
        if(!File.Exists(iso)||!File.Exists(exe))throw new FileNotFoundException("The game or ISO is missing. Run the installer to repair your installation.");
        var window=GameWindow();
        int n=Scale;
        // The match clock reads timing.txt. Menus retain the original 60 Hz pacing.
        string args="--game_data_root=\""+iso+"\" --resolution_scale="+n+" --draw_resolution_scale_x="+n+" --draw_resolution_scale_y="+n+
            " --window_width="+window.width+" --window_height="+window.height+" --fullscreen="+Flag(fullscreen)+" --show_fps="+Flag(showFps)+
            " --display_aspect="+aspects[aspect]+" --swap_post_effect="+smoothing[aa]+" --present_effect="+filters[post]+
            " --button_prompts="+controllers[prompts]+" --game_language="+languages[language]+
            " --framerate=60 --protect_zero=false --gpu_allow_invalid_fetch_constants=true --online=off --system_link=false --frame_log=true"+
            " --user_data_root=\""+Path.Combine(root,"user_data")+"\" --cache_root=\""+Path.Combine(root,"cache")+"\"";
        var info=new ProcessStartInfo(exe,args){UseShellExecute=false,WorkingDirectory=dist};
        info.EnvironmentVariables.Remove("TT_LAB_PAD");
        return info;
    }
 }
}
