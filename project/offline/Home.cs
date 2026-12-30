using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using Microsoft.Win32;

namespace TableTennisLauncher {
 public partial class MainWindow : Window {
    FrameworkElement home, settingsPage;
    readonly string artRoot=File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"portable.txt"))
        ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"launcher")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TableTennis","Launcher");
    string ArtFile {get{return Path.Combine(artRoot,"background.png");}}
    string FitFile {get{return Path.Combine(artRoot,"contain");}}
    bool contain;
    Button B(string key){return (Button)home.FindName(key);}
    TextBlock T(string key){return (TextBlock)home.FindName(key);}
    Image Hero {get{return (Image)home.FindName("Shot");}}
    void Label(string key,string value){
        var item=home.FindName(key);
        if(item is Button)((Button)item).Content=value;
        else ((TextBlock)item).Text=value;
    }
    void BuildHome(){
        using(var stream=typeof(MainWindow).Assembly.GetManifestResourceStream("Home.xaml"))
            home=(FrameworkElement)XamlReader.Load(stream);
        FontFamily=new FontFamily("Segoe UI");
        Foreground=Brushes.White;
        Background=new SolidColorBrush(Color.FromRgb(11,12,24));
        ResizeMode=ResizeMode.CanResize;
        double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Height-44)/733,(SystemParameters.WorkArea.Width-36)/1096));
        MinWidth=Math.Min(650,1096*scale);MinHeight=Math.Min(440,733*scale);
        Width=1096*scale;Height=733*scale;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        UseLayoutRounding=true;
        B("PlayTab").Click+=(s,e)=>B("Start").Focus();
        B("Quit").Click+=(s,e)=>Close();
        B("Profile").Click+=(s,e)=>OpenSettings();
        B("Settings").Click+=(s,e)=>OpenSettings();
        B("Choose").Click+=(s,e)=>ChooseArt();
        B("Artwork").Click+=(s,e)=>ChooseArt();
        B("ResetArt").Click+=(s,e)=>ResetArt();
        B("Fit").Click+=(s,e)=>ToggleFit();
        B("Start").Click+=(s,e)=>LaunchGame();
        EnablePositioning();
        Hero.AllowDrop=true;
        home.AllowDrop=true;
        home.PreviewDragOver+=(s,e)=>{
            e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
        };
        home.Drop+=(s,e)=>{
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null && files.Length==1) ChangeArt(files[0]);
            e.Handled=true;
        };
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape && Content!=home && !e.Handled){
                if(e.OriginalSource is ComboBox && ((ComboBox)e.OriginalSource).IsDropDownOpen)return;

                ShowHome();e.Handled=true;
            }
        };
        contain=File.Exists(FitFile);
        ShowHome();
        if(File.Exists(ArtFile)){
            try{DisplayArt(Decode(ArtFile));}
            catch(Exception){T("Status").Text=ArtError();}
        }
    }
    void ShowHome(){
        Content=home;
        Title="Table Tennis";
        Label("PlayTab","▷   Play");
        Label("Settings","⚙   Settings");
        Label("Artwork","▧   Change image");
        Label("Quit","Quit    ×");
        Label("Choose","Choose image…");
        Label("ResetArt","Reset image");
        Label("Guide","Quick guide");
        Label("Achievements","Achievements");
        Label("Photo","Photo mode");
        Label("Stats","Frame statistics");
        Label("ExitGame","Exit game");
        Title="Table Tennis   /   2.0.0";
        T("Kicker").Text="v2.0.0    /    OFFLINE";
        T("ProfileLabel").Text="MATCH SETTINGS";
        UpdateProfile();
        DisplayArt(Hero.Source);
    }
    string ArtError(){
        return "Could not read or save the image. Choose a PNG, JPG or BMP file.";
    }
    static BitmapSource Decode(string path){
        using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(f.Length>64L*1024*1024)throw new InvalidDataException();
            var dec=BitmapDecoder.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            if(!(dec is PngBitmapDecoder || dec is JpegBitmapDecoder || dec is BmpBitmapDecoder))throw new InvalidDataException();
            var original=dec.Frames[0];
            int w=original.PixelWidth,h=original.PixelHeight;
            if(w<1 || h<1 || (long)w*h>64000000)throw new InvalidDataException();
            f.Position=0;
            var bmp=new BitmapImage();
            bmp.BeginInit();bmp.StreamSource=f;bmp.CacheOption=BitmapCacheOption.OnLoad;

            if(w>=h && w>4096)bmp.DecodePixelWidth=4096;
            else if(h>w && h>4096)bmp.DecodePixelHeight=4096;
            bmp.EndInit();bmp.Freeze();
            return bmp;
        }
    }
    void DisplayArt(ImageSource image){
        Hero.Source=image;
        ((UIElement)home.FindName("DefaultArt")).Visibility=image==null?Visibility.Visible:Visibility.Hidden;
        LoadPhoto(image as BitmapSource);
        B("ResetArt").IsEnabled=image!=null || File.Exists(ArtFile);
        if(image==null){
            Label("Fit","Drop an image here   ·   PNG, JPG, BMP");
        }else if(contain)Label("Fit","Fill frame");
        else Label("Fit","Fit entire image");
    }
    void ImportArt(string path){
        var decoded=Decode(path);
        Directory.CreateDirectory(artRoot);
        string tmp=Path.Combine(artRoot,Guid.NewGuid().ToString("N")+".tmp");
        try{
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(decoded));
            using(var output=File.Open(tmp,FileMode.CreateNew,FileAccess.Write))encoder.Save(output);
            if(File.Exists(ArtFile))File.Replace(tmp,ArtFile,null);
            else File.Move(tmp,ArtFile);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
        DisplayArt(decoded);
    }
    void ChangeArt(string path){
        try{ImportArt(path);}catch(Exception){MessageBox.Show(this,ArtError(),Title);}
    }
    void ChooseArt(){
        var dialog=new OpenFileDialog{Filter="PNG, JPG, BMP|*.png;*.jpg;*.jpeg;*.bmp",CheckFileExists=true};
        if(dialog.ShowDialog(this)==true)ChangeArt(dialog.FileName);
    }
    void ToggleFit(){
        if(Hero.Source==null){ChooseArt();return;}
        try{
            if(contain)File.Delete(FitFile);else File.WriteAllText(FitFile,"1");
            contain=!contain;DisplayArt(Hero.Source);
        }catch(IOException ex){MessageBox.Show(this,ex.Message,Title);}
        catch(UnauthorizedAccessException ex){MessageBox.Show(this,ex.Message,Title);}
    }
    void ResetArt(){
        try{
            if(File.Exists(FitFile))File.Delete(FitFile);
            if(File.Exists(ArtFile))File.Delete(ArtFile);
            contain=false;DisplayArt(null);
        }catch(IOException ex){MessageBox.Show(this,ex.Message,Title);}
        catch(UnauthorizedAccessException ex){MessageBox.Show(this,ex.Message,Title);}
    }

 }
}
