using System.Diagnostics;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Collections.Generic;

static class Program {
 [DllImport("user32.dll")] public static extern uint RegisterWindowMessage(string name);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 public static readonly uint RestoreMsg=RegisterWindowMessage("ColorBetween_Show_2BC93149");
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 public static string TextResource(string key){
  using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(key)))return r.ReadToEnd();
 }
 public static byte[] TestLut(){
  byte[] lut=new byte[65*65*65*4];
  for(int i=0;i<lut.Length;i+=4){lut[i]=(byte)((i/260%65)*255/64);lut[i+1]=(byte)((i/4%65)*255/64);lut[i+2]=(byte)(i/16900*255/64);lut[i+3]=255;}
  return lut;
 }
 static int VerifyMonitor(){
  var screen=Screen.PrimaryScreen.Bounds;
  Layer overlay=null;
  using(var form=new Form()){
   try{
    form.FormBorderStyle=FormBorderStyle.None;form.StartPosition=FormStartPosition.Manual;
    form.Bounds=new Rectangle(screen.Left+screen.Width/2-80,screen.Top+screen.Height/2-80,160,160);
    form.ShowInTaskbar=false;form.TopMost=true;form.BackColor=Color.Red;form.Show();form.Refresh();
    var watch=Stopwatch.StartNew();
    while(watch.ElapsedMilliseconds<300){Application.DoEvents();Thread.Sleep(8);}
    byte[] lut=TestLut();
    for(int i=0;i<lut.Length;i+=4){
     if(lut[i+1]>230&&lut[i]<20&&lut[i+2]<20)continue;
     var tmp=lut[i];lut[i]=lut[i+1];lut[i+1]=tmp;
    }
    overlay=new Layer(screen);overlay.Test=true;overlay.Begin(lut);watch.Restart();
    long visibleAt=0;int pulses=0,matches=0;int lastFrame=0;
    while(watch.ElapsedMilliseconds<4800){
     Application.DoEvents();Thread.Sleep(10);
     if(overlay.error!=null)throw new Exception(overlay.error);
     if(overlay.frames==0)continue;
     if(visibleAt==0){overlay.Reveal();visibleAt=watch.ElapsedMilliseconds;}
     var age=watch.ElapsedMilliseconds-visibleAt;
     if(age>pulses*140){pulses++;form.BackColor=pulses%2==0?Color.Red:Color.FromArgb(253,0,0);form.Refresh();}
     if(age>300&&overlay.frames>lastFrame){lastFrame=overlay.frames;if(overlay.green)matches++;}
     if(age>1500)break;
    }
    Console.WriteLine("Monitor pipeline frames="+overlay.frames+" green matches="+matches+" overlay visible="+overlay.Visible);
    return matches>=2&&overlay.Visible?0:1;
   }catch(Exception e){Console.WriteLine(e);return 1;}
   finally{
    if(overlay!=null){
     overlay.Stop();var watch=Stopwatch.StartNew();
     while(overlay.Worker!=null&&overlay.Worker.IsAlive&&watch.ElapsedMilliseconds<1500){Application.DoEvents();Thread.Sleep(5);}
     Console.WriteLine("Overlay hidden="+!overlay.Visible+" worker stopped="+!overlay.Worker.IsAlive);overlay.Dispose();
    }
    form.Close();
   }
  }
 }
 [STAThread] static int Main(string[] args){
  SetProcessDpiAwarenessContext(new IntPtr(-4));
  Application.EnableVisualStyles();
  if(args.Length>0&&args[0]=="--test"){
   try{using(var r=new Renderer()){r.Init(IntPtr.Zero,32,32,TestLut(),args.Length>1);r.Test();}Console.WriteLine("D3D11 PASS");return 0;}
   catch(Exception ex){Console.WriteLine(ex);return 1;}
  }
  if(args.Length>0&&args[0]=="--verify-monitor")return VerifyMonitor();
  if(args.Length>0&&args[0]=="--verify"){
   ControlPanel.Smoke=true;
   Application.Run(new ControlPanel());return ControlPanel.Passed?0:1;
  }
  using(var mutex=new Mutex(false,@"Local\ColorBetweenDesktop1")){try{if(!mutex.WaitOne(0)){PostMessage(new IntPtr(0xffff),RestoreMsg,IntPtr.Zero,IntPtr.Zero);return 0;}}catch(AbandonedMutexException){} Application.Run(new ControlPanel());} return 0;
 }
}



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
 public bool Test;public volatile bool green; public Thread Worker;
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
     r.Probe=Test;r.Init(hwnd,area.Width,area.Height,table,false);
     cap.Start(r.D,monitor,area.Width,area.Height,false);
     while(!stop){
      if(cap.Draw(r)){if(Test)green=r.Green;lastFrame=Environment.TickCount;frames++;if(!visible)Thread.Sleep(5);}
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

sealed class ControlPanel : Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 public static bool Smoke,Passed;
 static void Report(string text){Console.WriteLine(text);Console.Out.Flush();}
 async void CaptureLayout(){
  try{
   if(Environment.GetCommandLineArgs().Length>2){
    foreach(string name in new[]{"layout","tests","advanced","compact"}){
     if(name=="compact")Size=new Size(820,690);
     if(name!="layout")Post("layout|"+(name=="compact"?"home":name));
     await System.Threading.Tasks.Task.Delay(220);
     using(var stream=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png")))
      await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
    }
   }
   ProbeWindow();
  }catch(Exception e){Report(e.ToString());exit=true;Close();}
 }
 void ProbeWindow(){
  using(var form=new Form()){
   form.FormBorderStyle=FormBorderStyle.None;form.StartPosition=FormStartPosition.Manual;
   form.Bounds=new Rectangle(30,30,320,240);form.BackColor=Color.Red;form.ShowInTaskbar=false;form.Show();form.Refresh();
   var target=form.Handle;
   var worker=new Thread(delegate(){
    try{
     Marshal.ThrowExceptionForHR(global::Capture.RoInitialize(1));
     try{
      using(var r=new Renderer())using(var cap=new Capture()){
       r.Init(IntPtr.Zero,320,240,Program.TestLut(),false);
       cap.Start(r.D,target,320,240,true);
       var wait=Stopwatch.StartNew();bool valid=false;
       while(wait.ElapsedMilliseconds<4000){
        if(cap.Draw(r)&&(r.Pixel()&0xffffff)==0x00ff00){valid=true;break;}
        Thread.Sleep(8);
       }
       if(!valid)throw new Exception("No matching capture pixel");
       Report("Window capture + D3D11 PASS");
       Passed=true;
      }
     }finally{global::Capture.RoUninitialize();}
    }catch(Exception e){Report(e.ToString());}
   });worker.IsBackground=true;worker.Start();
   while(worker.IsAlive){Application.DoEvents();Thread.Sleep(8);}
   form.Close();
  }
  exit=true;Close();
 }
 readonly WebView2 web=new WebView2();
 readonly NotifyIcon tray=new NotifyIcon();
 readonly List<Layer> layers=new List<Layer>(),closing=new List<Layer>();
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=150};
 readonly Stopwatch watch=new Stopwatch();
 readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ColorBetween");
 readonly string home="https://colorbetween.invalid/";
 byte[] table;
 string profile="",label="",message="필터 꺼짐";
 bool exit,ready,preview,shown,hasKey;
 int monitorIndex=-1;
 public ControlPanel(){
  Text="색 사이 · Windows 화면 필터";Width=1190;Height=880;MinimumSize=new Size(650,500);
  StartPosition=FormStartPosition.CenterScreen;Icon=SystemIcons.Application;
  BackColor=Color.FromArgb(16,20,26);Controls.Add(web);web.Dock=DockStyle.Fill;
  var menu=new ContextMenuStrip();
  menu.Items.Add("설정 열기 · 보정 해제",null,delegate{OpenPanel();});
  menu.Items.Add("필터 켜기 / 끄기",null,delegate{Toggle();});
  menu.Items.Add("즉시 해제",null,delegate{StopAll("필터 꺼짐");});
  menu.Items.Add("종료",null,delegate{exit=true;Close();});
  tray.ContextMenuStrip=menu;tray.Icon=SystemIcons.Application;tray.Text="색 사이 · 필터 꺼짐";tray.Visible=true;
  tray.DoubleClick+=delegate{OpenPanel();};
  timer.Tick+=delegate{Poll();};timer.Start();
  Shown+=delegate{if(Smoke){Opacity=0;watch.Start();}Initialize();};
 }
 async void Initialize(){
  try{
   hasKey=Smoke||RegisterHotKey(Handle,90,0x4003,0x77);
   Directory.CreateDirectory(root);
   var env=await CoreWebView2Environment.CreateAsync(null,Smoke?Path.Combine(Path.GetTempPath(),"ColorBetweenWebTest"):Path.Combine(root,"View"));
   await web.EnsureCoreWebView2Async(env);
   var core=web.CoreWebView2;
   core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
   core.Settings.AreBrowserAcceleratorKeysEnabled=false;
   core.Settings.IsStatusBarEnabled=false;
   core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
   byte[] doc=System.Text.Encoding.UTF8.GetBytes(Program.TextResource("ui").Replace("</script></html>", "\n"+Program.TextResource("bridge")+"\n</script></html>"));
   core.WebResourceRequested+=(s,e)=>{
    if(e.Request.Uri==home)e.Response=env.CreateWebResourceResponse(new MemoryStream(doc),200,"OK","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
    else if(e.Request.Uri.StartsWith("http"))e.Response=env.CreateWebResourceResponse(null,403,"Forbidden","");
   };
   core.NavigationStarting+=(s,e)=>{if(e.Uri!=home)e.Cancel=true;};
   core.NewWindowRequested+=(s,e)=>{e.Handled=true;};
   core.WebMessageReceived+=(s,e)=>{if(e.Source==home)Receive(e.TryGetWebMessageAsString());};
   core.ProcessFailed+=delegate{StopAll("설정 화면 오류로 중지했습니다.");};
   core.Navigate(home);
  }catch(Exception ex){if(Smoke)Report(ex.ToString());else MessageBox.Show(ex.Message,"색 사이 시작 실패");exit=true;Close();}
 }
 void Post(string text){if(ready&&web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsString(text);}
 void Status(string msg){message=msg;Post("status|"+msg);}
 void Receive(string input){
  try{
   if(input=="ready"){
    ready=true;
    Post("monitors|"+String.Join("|",Array.ConvertAll(Screen.AllScreens,s=>s.DeviceName+" · "+s.Bounds.Width+"×"+s.Bounds.Height)));
    if(Smoke){Report("WebView2 ready");Status("필터 꺼짐");Post("smoke");return;}
    string path=Path.Combine(root,"settings.json");
    if(File.Exists(path)&&new FileInfo(path).Length<50000)Post("load|"+File.ReadAllText(path));
    Status(message+(hasKey?" · Ctrl + Alt + F8 전환":" · 단축키 등록 실패, 적용 불가"));return;
   }
   if(input=="off"){StopAll("필터 꺼짐");return;}
   if(input=="exit"){exit=true;Close();return;}
   if(input=="clear"){table=null;StopAll("설정 변경 · 다시 적용해 주세요.");return;}
   if(!input.StartsWith("apply|"))return;
   string[] fields=input.Split('|');if(fields.Length!=6)throw new Exception("설정 형식 오류");
   int mode=int.Parse(fields[1]);int screen=int.Parse(fields[2]);
   if(mode<0||mode>2||screen< -1||screen>=Screen.AllScreens.Length||fields[3].Length>60||fields[4].Length>50000)throw new Exception("설정 범위 오류");
   var bytes=Convert.FromBase64String(fields[5]);
   if(bytes.Length!=65*65*65*4)throw new Exception("색상표 크기 오류");
   if(Smoke){
    if(fields[1]!="1"||fields[3].Length==0)throw new Exception("Bridge settings failed");
    int offset=(12+65*39+4225*14)*4;
    if(bytes[offset]>=48||bytes[offset+3]!=255)throw new Exception("Green band check failed");
    Report("Green LUT sample "+bytes[offset]+","+bytes[offset+1]+","+bytes[offset+2]);
    Report("LUT "+bytes.Length+" bytes · "+fields[3]);
    BeginInvoke(new Action(CaptureLayout));return;
   }
   profile=fields[4];label=fields[3];monitorIndex=screen;
   if(mode!=1){
    string path=Path.Combine(root,"settings.json");
    File.WriteAllText(path+".tmp",profile);
    if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
   }
   table=mode==0?null:bytes;
   if(mode==0){StopAll("보정 없음 · 설정 저장 완료");return;}
   Start(mode==1);
  }catch(Exception ex){if(Smoke)Report(ex.ToString());StopAll("적용 실패 · "+ex.Message);}
 }
 void Start(bool test){
  if(!hasKey){Status("단축키 등록 실패로 적용할 수 없습니다.");return;}
  if(table==null){OpenPanel();Status("설정에서 적용할 보정을 선택하세요.");return;}
  if(layers.Count>0||closing.Count>0){Status("화면을 정리하는 중입니다. 잠시 후 다시 시도하세요.");return;}
  preview=test;shown=false;watch.Restart();
  try{
   var screens=Screen.AllScreens;
   if(monitorIndex>=screens.Length)throw new Exception("모니터를 다시 선택하세요.");
   for(int i=0;i<screens.Length;i++){
    if(monitorIndex>=0&&monitorIndex!=i)continue;
    var layer=new Layer(screens[i].Bounds);layers.Add(layer);layer.Begin(table);
   }
   Status("캡처 시작 중");Hide();
  }catch(Exception ex){StopAll(ex.Message);OpenPanel();}
 }
 void StopAll(string text){
  foreach(var l in layers){l.Stop();closing.Add(l);}
  layers.Clear();tray.Text="색 사이 · 필터 꺼짐";Status(text);
 }
 void Poll(){if(Smoke&&watch.ElapsedMilliseconds>18000){Report("Timeout");exit=true;Close();return;}
  for(int i=closing.Count-1;i>=0;i--){
   var l=closing[i];if(l.Worker!=null&&l.Worker.IsAlive)continue;
   l.Dispose();closing.RemoveAt(i);
  }
  if(layers.Count==0)return;
  foreach(var l in layers)if(l.error!=null){StopAll("출력 오류 · "+l.error);OpenPanel();return;}
  if(!shown){
   if(layers.TrueForAll(l=>l.frames>0)){
    foreach(var l in layers)l.Reveal();shown=true;watch.Restart();
    tray.Text=preview?"색 사이 · 10초 미리보기":"색 사이 · 보정 중";
    Status("보정 중 · "+label);
   }else if(watch.ElapsedMilliseconds>5000){StopAll("캡처 응답 없음");OpenPanel();}
  }else if(layers.Exists(l=>unchecked((uint)(Environment.TickCount-l.lastFrame))>5000)){
   StopAll("5초간 새 프레임이 없어 해제했습니다.");OpenPanel();
  }else if(preview&&watch.ElapsedMilliseconds>=10000){StopAll("미리보기 종료 · 필터 꺼짐");OpenPanel();}
 }
 void Toggle(){if(layers.Count>0)StopAll("단축키로 해제했습니다.");else Start(false);}
 void OpenPanel(){if(layers.Count>0)StopAll("설정 중에는 전역 필터를 끕니다.");Show();WindowState=FormWindowState.Normal;Activate();}
 protected override void WndProc(ref Message m){
  if(Program.RestoreMsg!=0&&m.Msg==Program.RestoreMsg&&ready){OpenPanel();return;}
  if(m.Msg==0x312&&m.WParam.ToInt32()==90){Toggle();return;}
  if((m.Msg==0x7e||(m.Msg==0x218&&m.WParam.ToInt32()==4))&&ready){
   StopAll("화면 구성이 변경되었습니다. 모니터를 다시 선택하세요.");table=null;
   Post("monitors|"+String.Join("|",Array.ConvertAll(Screen.AllScreens,s=>s.DeviceName+" · "+s.Bounds.Width+"×"+s.Bounds.Height)));
  }
  base.WndProc(ref m);
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(!exit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();tray.ShowBalloonTip(2000,"색 사이","트레이에서 설정을 다시 열거나 종료할 수 있습니다.",ToolTipIcon.Info);return;}
  timer.Stop();ready=false;StopAll("");UnregisterHotKey(Handle,90);tray.Visible=false;tray.Dispose();
  foreach(var l in closing){if(l.Worker!=null)l.Worker.Join(300);l.Dispose();}
  base.OnFormClosing(e);
 }
}
