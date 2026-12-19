using System;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace ColorBetween;

public sealed partial class MainWindow {
    async Task Verify(){
        string log=App.Output("test.log");
        File.WriteAllText(log,"WinUI launch\n");
        try{
            // RenderTargetBitmap has no compositor Mica surface. Use the theme's fallback for snapshots.
            Root.Background=new Microsoft.UI.Xaml.Media.SolidColorBrush(Root.ActualTheme==Microsoft.UI.Xaml.ElementTheme.Dark?
                Windows.UI.Color.FromArgb(255,32,32,32):Windows.UI.Color.FromArgb(255,244,245,247));
            if(Settings.Read(s.Json()).Json()!=s.Json())throw new Exception("settings round trip");
            var quiz=new Quiz(Root.XamlRoot,true);
            var dialog=quiz.Show();
            var task=quiz.Ask("작동 확인",DrawPlate(2,0,35,8,0,s));
            await Task.Delay(400);quiz.Hide();await dialog;
            try{await task;throw new Exception("cancel failed");}catch(OperationCanceledException){}
            File.AppendAllText(log,"Settings + cancel OK\n");
            for(int t=1;t<=3;t++){
                var filter=new Filter(new Settings{preset=t});
                File.WriteAllBytes(App.Output("lut"+t+".bin"),filter.Table());
            }
            if(!Candidate([0,0,3,0],out var type)||type!=2||Candidate([0,2,2,0],out _))throw new Exception("Classifier");
            DrawPlate(2,0,35,8,0,s).ImageSource();
            using(var r=new Renderer()){r.Init(IntPtr.Zero,32,32,TestTable(),false);r.Test();}
            File.AppendAllText(log,"LUT + plate + GPU PASS\n");
            for(int p=0;p<6;p++){
                if(p==4){s.preset=0;Nav.SelectedItem=Nav.MenuItems[0];}
                else if(p==5){AppWindow.Resize(new Windows.Graphics.SizeInt32(820,690));s.preset=2;Build();}
                else Nav.SelectedItem=p==3?Nav.FooterMenuItems[0]:Nav.MenuItems[p];
                await Task.Delay(720);
                var img=new RenderTargetBitmap();
                await img.RenderAsync(Root);
                var bytes=(await img.GetPixelsAsync()).ToArray();
                using var bmp=new System.Drawing.Bitmap(img.PixelWidth,img.PixelHeight);
                var region=bmp.LockBits(new System.Drawing.Rectangle(0,0,img.PixelWidth,img.PixelHeight),System.Drawing.Imaging.ImageLockMode.WriteOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                System.Runtime.InteropServices.Marshal.Copy(bytes,0,region.Scan0,bytes.Length);bmp.UnlockBits(region);
                bmp.Save(App.Output("view"+p+".png"),System.Drawing.Imaging.ImageFormat.Png);
                File.AppendAllText(log,Heading.Text+" OK\n");
            }
            if(view?.Source==null)throw new Exception("No image");
            File.AppendAllText(log,"PASS\n");
        }catch(Exception e){File.AppendAllText(log,e.ToString());}
        finally{Quit();}
    }
    static byte[] TestTable(){
        var b=new byte[65*65*65*4];
        for(int i=0;i<b.Length;i+=4){b[i+1]=255;b[i+3]=255;}
        return b;
    }
}
