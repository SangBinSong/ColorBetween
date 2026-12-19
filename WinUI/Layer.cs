using System.Diagnostics;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
sealed class Layer : Form {
 [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h,uint a);
 [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint c,byte alpha,uint f);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint f);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x80|0x08000000;return p;}}
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x84){m.Result=new IntPtr(-1);return;}
  base.WndProc(ref m);
 }
 volatile bool stop,visible;
 readonly Rectangle area;
 readonly IntPtr monitor,hwnd;
 public Thread Worker;
 public volatile int frames,lastFrame;
 public volatile string error;
 public Layer(Rectangle rect){
  area=rect;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
  Bounds=area;hwnd=Handle;monitor=MonitorFromPoint(new Point(rect.X+10,rect.Y+10),0);
  if(monitor==IntPtr.Zero||!SetLayeredWindowAttributes(hwnd,0,255,2)||!SetWindowDisplayAffinity(hwnd,17)){
   Dispose();throw new Exception("이 모니터의 캡처 중복 방지를 설정할 수 없습니다.");
  }
 }
 public void Begin(byte[] table){
  Worker=new Thread(delegate(){
   int hr=global::Capture.RoInitialize(1);
   try{
    Marshal.ThrowExceptionForHR(hr);
    using(var r=new Renderer())using(var cap=new Capture()){
     r.Init(hwnd,area.Width,area.Height,table,false);
     cap.Start(r.D,monitor,area.Width,area.Height,false);
     while(!stop){
      if(cap.Draw(r)){lastFrame=Environment.TickCount;frames++;if(!visible)Thread.Sleep(5);}
      else Thread.Sleep(3);
     }
    }
   }catch(Exception e){error=e.GetType().Name+" "+e.Message;}
   finally{if(hr>=0)global::Capture.RoUninitialize();}
  });Worker.IsBackground=true;Worker.Start();
 }
 public void Reveal(){
  if(visible)return;
  Show();
  SetWindowPos(hwnd,new IntPtr(-1),area.X,area.Y,area.Width,area.Height,0x10|0x40);
  visible=true;
 }
 public void Stop(){stop=true;Hide();}
}
