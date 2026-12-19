using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using SharpDX;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.D3DCompiler;
using Device=SharpDX.Direct3D11.Device;
using Resource=SharpDX.Direct3D11.Resource;
using Format=SharpDX.DXGI.Format;

// WinRT ABI. Keep all capture objects on the rendering thread.
sealed class Capture : IDisposable {
 [DllImport("combase.dll")] static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string s,int length,out IntPtr h);
 [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
 [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,out IntPtr factory);
 [DllImport("combase.dll")] public static extern int RoInitialize(int mode);
 [DllImport("combase.dll")] public static extern void RoUninitialize();
 [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr device,out IntPtr result);
 delegate int CreateItem(IntPtr p,IntPtr id,ref Guid iid,out IntPtr item);
 delegate int CreatePool(IntPtr p,IntPtr device,int fmt,int count,long size,out IntPtr pool);
 delegate int Get(IntPtr p,out IntPtr v);
 delegate int Call(IntPtr p);
 delegate int SetFlag(IntPtr p,byte v);
 delegate int Session(IntPtr p,IntPtr item,out IntPtr session);
 delegate int Interface(IntPtr p,ref Guid iid,out IntPtr result);
 static T Method<T>(IntPtr p,int index) where T:class {
  if(p==IntPtr.Zero)throw new InvalidOperationException("WinRT pointer");
  return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),index*IntPtr.Size),typeof(T));
 }
 static void OK(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 static IntPtr Factory(string name,string id){
  IntPtr h,p;Guid iid=new Guid(id);OK(WindowsCreateString(name,name.Length,out h));
  try{OK(RoGetActivationFactory(h,ref iid,out p));return p;}finally{WindowsDeleteString(h);}
 }
 static IntPtr Q(IntPtr p,string id){Guid g=new Guid(id);IntPtr r;OK(Marshal.QueryInterface(p,ref g,out r));return r;}
 static void Drop(ref IntPtr p){if(p!=IntPtr.Zero){Marshal.Release(p);p=IntPtr.Zero;}}
 static void Close(ref IntPtr p){
  if(p==IntPtr.Zero)return;
  IntPtr c=IntPtr.Zero;
  try{c=Q(p,"30d5a829-7fa4-4026-83bb-d75bae4ea99e");Method<Call>(c,6)(c);}catch(COMException){}finally{Drop(ref c);Drop(ref p);}
 }
 IntPtr item,device,pool,session;
 Get next;
 public void Start(Device d,IntPtr target,int w,int h,bool window){
  IntPtr f=Factory("Windows.Graphics.Capture.GraphicsCaptureItem","3628e81b-3cac-4c60-b7f4-23ce0e0c3356");
  Guid id=new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");
  try{OK(Method<CreateItem>(f,window?3:4)(f,target,ref id,out item));}finally{Drop(ref f);}
  using(var dx=d.QueryInterface<SharpDX.DXGI.Device>())OK(CreateDirect3D11DeviceFromDXGIDevice(dx.NativePointer,out device));
  f=Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool","589b103f-6bbc-5df5-a991-02e28b3b66d5");
  try{OK(Method<CreatePool>(f,6)(f,device,87,2,((long)h<<32)|(uint)w,out pool));}finally{Drop(ref f);}
  next=Method<Get>(pool,7);
  OK(Method<Session>(pool,10)(pool,item,out session));
  IntPtr s=Q(session,"2c39ae40-7d2e-5044-804e-8b6799d4cf9e");
  try{OK(Method<SetFlag>(s,7)(s,0));}finally{Drop(ref s);}
  OK(Method<Call>(session,6)(session));
 }
 public bool Draw(Renderer r){
  IntPtr frame,surface=IntPtr.Zero,access=IntPtr.Zero,tex;
  OK(next(pool,out frame));if(frame==IntPtr.Zero)return false;
  try{
   OK(Method<Get>(frame,6)(frame,out surface));
   access=Q(surface,"a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
   Guid iid=new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
   OK(Method<Interface>(access,3)(access,ref iid,out tex));
   using(var t=new Texture2D(tex))r.Draw(t);
   return true;
  }finally{Drop(ref access);Drop(ref surface);Close(ref frame);}
 }
 public void Dispose(){Close(ref session);Close(ref pool);Drop(ref device);Drop(ref item);}
}

sealed class Renderer : IDisposable {
 public bool Probe,Green; public Device D;
 DeviceContext ctx;
 SwapChain chain;
 Texture2D output;
 RenderTargetView target;
 VertexShader vs; PixelShader ps;
 SamplerState sampler; ShaderResourceView lut;
 int width,height;
 public void Init(IntPtr hwnd,int w,int h,byte[] data,bool warp){
  width=w;height=h;
  D=new Device(warp?DriverType.Warp:DriverType.Hardware,DeviceCreationFlags.BgraSupport);
  ctx=D.ImmediateContext;
  if(hwnd!=IntPtr.Zero){
   using(var dx=D.QueryInterface<SharpDX.DXGI.Device>())
   using(var ad=dx.Adapter)
   using(var f=ad.GetParent<Factory1>()){
    chain=new SwapChain(f,D,new SwapChainDescription{BufferCount=2,ModeDescription=new ModeDescription(w,h,new Rational(0,1),Format.B8G8R8A8_UNorm),Usage=Usage.RenderTargetOutput,OutputHandle=hwnd,SampleDescription=new SampleDescription(1,0),IsWindowed=true,SwapEffect=SwapEffect.Discard});
    f.MakeWindowAssociation(hwnd,WindowAssociationFlags.IgnoreAll);
    output=Resource.FromSwapChain<Texture2D>(chain,0);
   }
  }else output=new Texture2D(D,Desc(w,h,BindFlags.RenderTarget));
  target=new RenderTargetView(D,output);
  string shader=Program.TextResource("shader");
  using(var v=ShaderBytecode.Compile(shader,"VS","vs_5_0"))vs=new VertexShader(D,v);
  using(var p=ShaderBytecode.Compile(shader,"PS","ps_5_0"))ps=new PixelShader(D,p);
  var sd=SamplerStateDescription.Default();sd.Filter=Filter.MinMagMipLinear;sd.AddressU=sd.AddressV=sd.AddressW=TextureAddressMode.Clamp;
  sampler=new SamplerState(D,sd);
  using(var stream=DataStream.Create(data,true,false))
  using(var t=new Texture3D(D,new Texture3DDescription{Width=65,Height=65,Depth=65,MipLevels=1,Format=Format.R8G8B8A8_UNorm,BindFlags=BindFlags.ShaderResource,Usage=ResourceUsage.Immutable},new[]{new DataBox(stream.DataPointer,260,16900)}))lut=new ShaderResourceView(D,t);
  ctx.InputAssembler.PrimitiveTopology=PrimitiveTopology.TriangleList;
  ctx.Rasterizer.SetViewport(0,0,w,h);
  ctx.VertexShader.Set(vs);ctx.PixelShader.Set(ps);ctx.PixelShader.SetSampler(0,sampler);ctx.PixelShader.SetShaderResource(1,lut);
 }
 static Texture2DDescription Desc(int w,int h,BindFlags bind){return new Texture2DDescription{Width=w,Height=h,ArraySize=1,MipLevels=1,Format=Format.B8G8R8A8_UNorm,SampleDescription=new SampleDescription(1,0),BindFlags=bind};}
 public void Draw(Texture2D t){
  var desc=t.Description;
  if(desc.Width!=width||desc.Height!=height)throw new Exception("화면 크기가 변경되었습니다.");
  using(var srv=new ShaderResourceView(D,t)){
   ctx.OutputMerger.SetRenderTargets(target);
   ctx.PixelShader.SetShaderResource(0,srv);ctx.Draw(3,0);ctx.PixelShader.SetShaderResource(0,null);
   if(Probe){int pixel=Pixel();Green=((pixel>>8)&255)>200&&((pixel>>16)&255)<50;}
   if(chain!=null)chain.Present(1,PresentFlags.None);
  }
 }
 public int Pixel(){
  var desc=Desc(width,height,BindFlags.None);desc.Usage=ResourceUsage.Staging;desc.CpuAccessFlags=CpuAccessFlags.Read;
  using(var t=new Texture2D(D,desc)){
   ctx.CopyResource(output,t);
   var b=ctx.MapSubresource(t,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
   try{return Marshal.ReadInt32(b.DataPointer,b.RowPitch*(height/2)+4*(width/2));}finally{ctx.UnmapSubresource(t,0);}
  }
 }
 public void Test(){
  using(var t=new Texture2D(D,Desc(width,height,BindFlags.ShaderResource|BindFlags.RenderTarget)))
  using(var rt=new RenderTargetView(D,t)){
   ctx.ClearRenderTargetView(rt,new SharpDX.Mathematics.Interop.RawColor4(1,0,0,1));Draw(t);
   if((Pixel()&0xffffff)!=0x00ff00)throw new Exception("GPU pixel mismatch "+Pixel().ToString("X"));
  }
 }
 public void Dispose(){
  if(ctx!=null)ctx.ClearState();
  foreach(IDisposable o in new IDisposable[]{lut,sampler,ps,vs,target,output,chain,ctx,D})if(o!=null)o.Dispose();
 }
}
