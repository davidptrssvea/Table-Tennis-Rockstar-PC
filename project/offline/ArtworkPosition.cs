using System;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TableTennisLauncher {
 public partial class MainWindow {
    // All coordinates are local to the artwork grid so resizing the Viewbox
    // and changing Windows display scale do not affect the stored crop.
    const double PanelEnd=341;
    Grid artGrid;
    Border imageLayer,dragArea;
    Button resetPosition;
    TextBlock dragInfo;
    ImageBrush photo;
    string positionPath;
    bool dragging,moved;
    double zoom=1,centerX=.5,centerY=.5,spanX,spanY;
    Point startDrag;
    double initialZoom,initialX,initialY;
    double ImageLeft {get{return contain?PanelEnd:0;}}
    double ImageWidth {get{return artGrid.Width-ImageLeft;}}
    double ImageHeight {get{return artGrid.Height;}}

    void EnablePositioning(){
        artGrid=(Grid)Hero.Parent;
        imageLayer=new Border{IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(imageLayer,BitmapScalingMode.HighQuality);
        artGrid.Children.Insert(artGrid.Children.IndexOf(Hero)+1,imageLayer);
        // Keep all the menu controls and file drag-and-drop independent.
        dragArea=new Border{Background=Brushes.Transparent,Margin=new Thickness(PanelEnd,0,0,0),Cursor=Cursors.SizeAll,
            ToolTip="Drag to move. Scroll to zoom. Double-click to center."};
        artGrid.Children.Add(dragArea);
        dragArea.MouseLeftButtonDown+=(s,e)=>{
            if(photo==null)return;
            if(e.ClickCount==2){ResetPosition();e.Handled=true;return;}
            if(!dragArea.CaptureMouse())return;
            StartDrag(e.GetPosition(artGrid));e.Handled=true;
        };
        dragArea.MouseMove+=(s,e)=>{
            if(!dragging)return;
            if(e.LeftButton==MouseButtonState.Pressed)MovePhoto(e.GetPosition(artGrid));
            else EndDrag(false);
            e.Handled=true;
        };
        dragArea.MouseLeftButtonUp+=(s,e)=>{
            if(!dragging)return;
            MovePhoto(e.GetPosition(artGrid));EndDrag(false);e.Handled=true;
        };
        dragArea.LostMouseCapture+=(s,e)=>EndDrag(false);
        dragArea.MouseWheel+=(s,e)=>{
            if(photo==null||dragging)return;
            ZoomAt(e.GetPosition(artGrid),e.Delta);e.Handled=true;
        };
        PreviewKeyDown+=(s,e)=>{
            if(dragging&&e.Key==Key.Escape){EndDrag(true);e.Handled=true;}
        };
        Deactivated+=(s,e)=>EndDrag(false);
        Closing+=(s,e)=>EndDrag(false);

        var footer=(Canvas)B("Fit").Parent;
        dragInfo=new TextBlock{Text="Drag to move   ·   Scroll to zoom",FontSize=13,Foreground=Ink("#D7D8E0")};
        Canvas.SetLeft(dragInfo,310);Canvas.SetTop(dragInfo,649);
        resetPosition=new Button{Content="Reset position",Style=(Style)home.FindResource("Nav"),Height=40,
            FontSize=13,Foreground=Ink("#FF9477"),ToolTip="Center the image and reset zoom."};
        Canvas.SetRight(resetPosition,190);Canvas.SetTop(resetPosition,638);
        resetPosition.Click+=(s,e)=>ResetPosition();
        footer.Children.Add(dragInfo);footer.Children.Add(resetPosition);
    }
    static double Bound(double value,double low,double high){return Math.Max(low,Math.Min(high,value));}
    static double CropCenter(double requested,double span){
        // Fit mode can have padding. Keep the whole image within the padded
        // direction until zoom makes it large enough to fill the frame.
        double edge=Math.Max(0,Math.Min(span/2,1-span/2));
        return Bound(requested,edge,1-edge);
    }
    void DrawPhoto(){
        if(photo==null)return;
        double w=spanX/zoom,h=spanY/zoom;
        centerX=CropCenter(centerX,w);centerY=CropCenter(centerY,h);
        photo.Viewport=new Rect(.5-centerX/w,.5-centerY/h,1/w,1/h);
    }
    static bool ReadNumber(string text,out double v){
        return double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v);
    }
    string PositionFile(){
        // Use the image content rather than its filename. Import always writes
        // background.png, and different pictures need independent positions.
        string hash;
        using(var file=File.OpenRead(ArtFile))
        using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
        return Path.Combine(artRoot,"LauncherPositions",hash+(contain?".fit":"")+".txt");
    }
    void LoadPhoto(BitmapSource bitmap){
        EndDrag(false);
        var visible=bitmap==null?Visibility.Collapsed:Visibility.Visible;
        dragArea.Visibility=resetPosition.Visibility=dragInfo.Visibility=visible;
        Hero.Opacity=0;imageLayer.Background=null;photo=null;positionPath=null;
        if(bitmap==null)return;
        imageLayer.Margin=new Thickness(ImageLeft,0,0,0);
        zoom=1;centerX=centerY=.5;
        double ratio=ImageWidth/ImageHeight*bitmap.PixelHeight/bitmap.PixelWidth;
        spanX=contain?Math.Max(1,ratio):Math.Min(1,ratio);
        spanY=contain?Math.Max(1,1/ratio):Math.Min(1,1/ratio);
        try{
            positionPath=PositionFile();
            if(File.Exists(positionPath)&&new FileInfo(positionPath).Length<=256){
                var data=File.ReadAllText(positionPath).Trim().Split(' ');
                double z,x,y;
                if(data.Length==3&&ReadNumber(data[0],out z)&&ReadNumber(data[1],out x)&&ReadNumber(data[2],out y)
                   &&z>=1&&z<=4&&x>=0&&x<=1&&y>=0&&y<=1){zoom=z;centerX=x;centerY=y;}
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        photo=new ImageBrush(bitmap){Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.RelativeToBoundingBox,TileMode=TileMode.None};
        imageLayer.Background=photo;
        DrawPhoto();
    }
    void SavePosition(){
        if(photo==null)return;
        try{
            if(positionPath==null)throw new IOException();
            Directory.CreateDirectory(Path.GetDirectoryName(positionPath));
            string temp=positionPath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(temp,string.Format(CultureInfo.InvariantCulture,"{0:R} {1:R} {2:R}",zoom,centerX,centerY),Encoding.ASCII);
                if(File.Exists(positionPath))File.Replace(temp,positionPath,null);else File.Move(temp,positionPath);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }catch(IOException){Status("Could not save the image position.");}
        catch(UnauthorizedAccessException){Status("The image folder is read-only.");}
    }
    void ResetPosition(){
        EndDrag(true);zoom=1;centerX=centerY=.5;DrawPhoto();SavePosition();
    }
    void StartDrag(Point pt){
        startDrag=pt;initialX=centerX;initialY=centerY;initialZoom=zoom;
        dragging=true;moved=false;
    }
    static double RequiredZoom(double source,double target,double span,double initial){
        if(span>initial+1e-8)return initial;
        return span*Math.Max(target/source,(1-target)/(1-source));
    }
    void MovePhoto(Point p){
        if(!dragging)return;
        Vector delta=p-startDrag;
        if(!moved&&Math.Max(Math.Abs(delta.X),Math.Abs(delta.Y))<3)return;
        moved=true;
        double dx=Math.Abs(delta.X)<3?0:delta.X/ImageWidth;
        double dy=Math.Abs(delta.Y)<3?0:delta.Y/ImageHeight;
        double ax=Bound((startDrag.X-ImageLeft)/ImageWidth,.25,.75);
        double ay=Bound(startDrag.Y/ImageHeight,.25,.75);
        double sx=initialX+(ax-.5)*spanX/initialZoom;
        double sy=initialY+(ay-.5)*spanY/initialZoom;
        // At the edge increase zoom only as much as the drag requires. This
        // allows a square photo to move horizontally from its starting crop.
        zoom=Bound(Math.Max(RequiredZoom(sx,ax+dx,spanX,initialZoom),RequiredZoom(sy,ay+dy,spanY,initialZoom)),initialZoom,4);
        centerX=sx+(.5-ax-dx)*spanX/zoom;
        centerY=sy+(.5-ay-dy)*spanY/zoom;
        DrawPhoto();
    }
    void EndDrag(bool cancel){
        if(!dragging)return;
        dragging=false;
        if(dragArea.IsMouseCaptured)dragArea.ReleaseMouseCapture();
        if(cancel){zoom=initialZoom;centerX=initialX;centerY=initialY;DrawPhoto();}
        else if(moved)SavePosition();
    }
    void ZoomAt(Point p,int delta){
        double old=zoom;
        zoom=Bound(zoom*Math.Pow(1.12,delta/120.0),1,4);
        if(zoom<1.00001)zoom=1;
        if(old==zoom)return;
        centerX+=((p.X-ImageLeft)/ImageWidth-.5)*spanX*(1/old-1/zoom);
        centerY+=(p.Y/ImageHeight-.5)*spanY*(1/old-1/zoom);
        DrawPhoto();SavePosition();
    }
 }
}
