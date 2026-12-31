using System; using System.Collections.Generic; using System.Linq; using PcMonitor;
class DeadModule:RAMSPDToolkit.Windows.Driver.Interfaces.IPawnIOModule{public int Execute(string n,long[] i,uint a,long[] o,uint b,out uint r){r=0;return -1;} public void Dispose(){}}
class Fake : IHardwareSource {
  public Snapshot Next; public List<string> Calls=new List<string>(); public bool Driver;
  public string Problem; public string LoadDriver(bool on){Calls.Add("load "+on);if(Problem==null)Loaded=on;return Problem;} public bool Loaded; public bool DriverLoaded{get{return Loaded;}}
  public void Open(bool d){Driver=d;Calls.Add("open "+d);} public Snapshot Read(){return Next;}
  public void SetDuty(string i,int d,int floor){Floors[i]=floor;Calls.Add(i+"="+d);} public void Release(string i,bool f,int floor){Floors[i]=floor;Calls.Add("release "+i+" "+f);} public Dictionary<string,int> Floors=new Dictionary<string,int>();
  public void ReleaseAll(){} public void Reassert(){} public string Describe(){return "";} public void Dispose(){} }
static class Lhm { // the real, internal LHM classes, without any hardware behind them
  const System.Reflection.BindingFlags F=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
  static readonly System.Reflection.Assembly A=typeof(LibreHardwareMonitor.Hardware.IControl).Assembly;
  public static object Blank(string t){return System.Runtime.Serialization.FormatterServices.GetUninitializedObject(A.GetType("LibreHardwareMonitor.Hardware."+t,true));}
  public static void Set(object o,string f,object v){o.GetType().GetField(f,F).SetValue(o,v);}
  public static object Chip(string name,byte[] mode,bool[] taken,byte[] command=null){ object c=Blank("Motherboard.Lpc.Nct677X"); var f=c.GetType().GetField("<Chip>k__BackingField",F); f.SetValue(c,Enum.Parse(f.FieldType,name)); Set(c,"_initialFanControlMode",mode); Set(c,"_restoreDefaultFanControlRequired",taken); Set(c,"_initialFanPwmCommand",command??new byte[8]); return c; }
  // records every value LHM would send to the fan
  public static LibreHardwareMonitor.Hardware.IControl Control(List<string> sent){
    object c=Blank("Control"); var t=c.GetType(); Set(c,"_settings",System.Activator.CreateInstance(typeof(Quiet)));
    Set(c,"<Identifier>k__BackingField",new LibreHardwareMonitor.Hardware.Identifier("test"));
    foreach(string ev in new[]{"ControlModeChanged","SoftwareControlValueChanged"}){ var e=t.GetEvent(ev,F); Action<object> h=x=>{var i=(LibreHardwareMonitor.Hardware.IControl)x; sent.Add(i.ControlMode==LibreHardwareMonitor.Hardware.ControlMode.Software?i.SoftwareValue.ToString():"bios");};
      e.GetAddMethod(true).Invoke(c,new object[]{Delegate.CreateDelegate(e.EventHandlerType,h.Target,h.Method)}); }
    return (LibreHardwareMonitor.Hardware.IControl)c; }
  public class Quiet : LibreHardwareMonitor.Hardware.ISettings { public bool Contains(string n){return false;} public void SetValue(string n,string v){} public string GetValue(string n,string v){return v;} public void Remove(string n){} }
}
// the user interface at different scales, without showing it
static class Ui {
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w,int m,IntPtr a,IntPtr b);
  // what Windows sends when a window lands on a monitor with other scaling
  public static void Move(System.Windows.Forms.Form f,int dpi,System.Drawing.Rectangle r){ IntPtr p=System.Runtime.InteropServices.Marshal.AllocHGlobal(16); System.Runtime.InteropServices.Marshal.Copy(new[]{r.Left,r.Top,r.Right,r.Bottom},0,p,4); SendMessage(f.Handle,0x2E0,new IntPtr(dpi|dpi<<16),p); System.Runtime.InteropServices.Marshal.FreeHGlobal(p); }
  // the user pulling an edge until the window has this size, then waiting until it has settled
  public static void Pull(System.Windows.Forms.Form f,int w,int h){ Wait(300); SendMessage(f.Handle,0x231,IntPtr.Zero,IntPtr.Zero); IntPtr p=System.Runtime.InteropServices.Marshal.AllocHGlobal(16); System.Runtime.InteropServices.Marshal.Copy(new[]{f.Left,f.Top,f.Left+w,f.Top+h},0,p,4); SendMessage(f.Handle,0x214,new IntPtr(8),p); System.Runtime.InteropServices.Marshal.FreeHGlobal(p); f.Size=new System.Drawing.Size(w,h); SendMessage(f.Handle,0x232,IntPtr.Zero,IntPtr.Zero); Wait(900); }
  public static void Wait(int ms){ var c=System.Diagnostics.Stopwatch.StartNew(); while(c.ElapsedMilliseconds<ms){ System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(10); } }
  // position, size and font of everything in the window
  public static string Walk(System.Windows.Forms.Control c){ return string.Concat(c.Controls.Cast<System.Windows.Forms.Control>().Select(x=>x.GetType().Name+" "+x.Text+" "+x.Bounds+" "+x.Font.Size+"\n"+(x is System.Windows.Forms.UpDownBase?"":Walk(x)))); }
  public static string Diff(string a,string b){ var x=a.Split('\n'); var y=b.Split('\n'); for(int i=0;i<Math.Max(x.Length,y.Length);i++){ string p=i<x.Length?x[i]:"-",q=i<y.Length?y[i]:"-"; if(p!=q) return p+" <> "+q; } return "same"; }
}
static class T { static int bad,n; static string Tmp(string f){return System.IO.Path.Combine(System.IO.Path.GetTempPath(),f);} static void Is(string w,object a,object b){n++; if(!Equals(a,b)){bad++;Console.WriteLine("FAIL "+w+": got "+a+" want "+b);}}
 static string Hex(byte[] b){return string.Join(" ",b.Select(x=>x.ToString()));}
 static Snapshot Snap(float? c,float? g,float mb,float hub){var s=new Snapshot{Cpu=c,Gpu=g};s.Fans.Add(new FanReading{Id="mbX",Kind=FanKind.Motherboard,DefaultName="m",Rpm=mb});s.Fans.Add(new FanReading{Id="hub0/0",Kind=FanKind.Hub,DefaultName="h",Rpm=hub});return s;}
 static int Main(){ System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.ThrowException);
  var t0=new DateTime(2026,1,1); var mb=FanSettings.Default("a",FanKind.Motherboard); var st=new FanState();
  Is("untouched",FanLogic.Decide(mb,FanKind.Motherboard,st,95,95,true,t0),(int?)null);
  mb.Mode=FanMode.Fixed; mb.Fixed=0; Is("pump floor",FanLogic.Decide(mb,FanKind.Motherboard,st,50,50,false,t0),(int?)30);
  mb.Fixed=300; Is("cap",FanLogic.Decide(mb,FanKind.Motherboard,st,50,50,false,t0),(int?)100);
  mb.Fixed=40; Is("emergency",FanLogic.Decide(mb,FanKind.Motherboard,st,50,50,true,t0),(int?)100);
  mb.Mode=FanMode.Curve; st=new FanState();
  Is("curve low",FanLogic.Decide(mb,FanKind.Motherboard,st,20,null,false,t0),(int?)35);
  Is("curve mid",FanLogic.Decide(mb,FanKind.Motherboard,st,50,null,false,t0),(int?)42);
  Is("curve top",FanLogic.Decide(mb,FanKind.Motherboard,st,99,null,false,t0),(int?)100);
  Is("slow drop",FanLogic.Decide(mb,FanKind.Motherboard,st,40,null,false,t0),(int?)96);
  Is("missing brief",FanLogic.Decide(mb,FanKind.Motherboard,st,null,null,false,t0),(int?)96);
  Is("missing long",FanLogic.Decide(mb,FanKind.Motherboard,st,null,null,false,t0.AddSeconds(10)),(int?)70);
  st=new FanState(); Is("missing at start",FanLogic.Decide(mb,FanKind.Motherboard,st,null,60,false,t0),(int?)70);
  st=new FanState(); var a=FanLogic.Decide(mb,FanKind.Motherboard,st,60,null,false,t0); Is("hysteresis",FanLogic.Decide(mb,FanKind.Motherboard,st,58,null,false,t0),a);
  mb.Points=new List<CurvePoint>(); st=new FanState(); Is("empty curve",FanLogic.Decide(mb,FanKind.Motherboard,st,60,null,false,t0),(int?)70);
  mb.Points=new List<CurvePoint>{new CurvePoint(50,10),new CurvePoint(50,60)}; Is("same T",FanLogic.Decide(mb,FanKind.Motherboard,new FanState(),50,null,false,t0)>=30,true);
  Is("hottest",FanLogic.Pick(TempSource.Hottest,60,70),(float?)70); Is("hottest gpu only",FanLogic.Pick(TempSource.Hottest,null,70),(float?)70);
  var o=new OverheatLatch(); o.Update(95,50);o.Update(95,50); Is("latch waits",o.Active,false); o.Update(95,50); Is("latch on",o.Active,true); o.Update(85,50); Is("latch holds",o.Active,true); o.Update(80,50); Is("latch off",o.Active,false);
  // expected values computed by hand from the documented formulas
  Is("SLI speed 100",Hex(HubProtocol.SpeedMessage(HubType.SLInfinity,0,100)),"224 32 0 100");
  Is("SLI speed 50",Hex(HubProtocol.SpeedMessage(HubType.SLInfinity,3,50)),"224 35 0 56");
  Is("SL speed 100",Hex(HubProtocol.SpeedMessage(HubType.SL,1,100)),"224 33 0 100");
  Is("ALv2 speed 50",Hex(HubProtocol.SpeedMessage(HubType.ALv2,1,50)),"224 33 0 54");
  Is("manual ch3 SLI",Hex(HubProtocol.ModeMessage(HubType.SLInfinity,2,false)),"224 16 98 64");
  Is("sync ch4 SL",Hex(HubProtocol.ModeMessage(HubType.SL,3,true)),"224 16 49 136");
  var r=new byte[65]; r[3]=5;r[4]=220; Is("rpm SLI ch2",HubProtocol.Rpm(HubType.SLInfinity,r,1),(int?)1500); Is("rpm v2 offset",HubProtocol.Rpm(HubType.SLv2,new byte[]{224,0,5,220},0),(int?)1500);
  Is("unknown pid",HubProtocol.Identify(0x0cf2,0x1234),(HubType?)null);
  // engine
  bool ac=false; var hw=new Fake{Next=Snap(60,60,1500,900)}; var cfg=new Settings{UseDriver=true};
  var e=new Engine(hw,cfg,Tmp("pm-s.json"),Tmp("pm-r.txt"),()=>ac);
  e.Tick(t0); Is("hands off by default",hw.Calls.Count,0);
  var f=FanSettings.Default("mbX",FanKind.Motherboard); f.Mode=FanMode.Fixed;f.Fixed=55; cfg.Fans.Add(f); e.Tick(t0); Is("set",hw.Calls.Last(),"mbX=55");
  hw.Next=Snap(60,60,0,900); string alert=null; e.Alert+=m=>alert=m; for(int i=0;i<6;i++)e.Tick(t0); Is("stalled pump",hw.Calls.Last(),"mbX=100"); Is("alert",alert!=null,true);
  hw.Next=Snap(60,60,1500,900); e.Tick(t0); Is("recovered",hw.Calls.Last(),"mbX=55");
  f.Mode=FanMode.Untouched; e.Tick(t0); Is("released",hw.Calls.Last(),"release mbX False"); int k=hw.Calls.Count; e.Tick(t0); Is("released once",hw.Calls.Count,k);
  f.Mode=FanMode.Fixed; f.Fixed=55; f.Device=Device.Aio; f.Model="TRYX Panorama SE 360"; e.Tick(t0); Is("engine passes the cooler's minimum",hw.Calls.Last()+" "+hw.Floors["mbX"],"mbX=80 80");
  f.Model="DeepCool LS720"; e.Tick(t0); Is("engine hands a 100% cooler back",hw.Calls.Last()+" "+hw.Floors["mbX"],"release mbX False 100"); k=hw.Calls.Count; hw.Next=Snap(95,60,1500,900); for(int i=0;i<4;i++)e.Tick(t0); Is("engine never drives it",hw.Calls.Count,k);
  hw.Next=Snap(60,60,1500,900); for(int i=0;i<4;i++)e.Tick(t0); f.Mode=FanMode.Untouched; f.Device=Device.NotSet; f.Model=null; e.Tick(t0);
  e.UseDriver(true); e.Pump(); int kc=hw.Calls.Count; ac=true; for(int i=0;i<5;i++)e.Tick(t0); ac=false; for(int i=0;i<5;i++)e.Tick(t0); Is("faceit start and stop change nothing",hw.Calls.Skip(kc).Any(x=>x.StartsWith("open")||x.StartsWith("load")),false);
  var h=FanSettings.Default("hub0/0",FanKind.Hub); h.Mode=FanMode.Auto; cfg.Fans.Add(h); e.Tick(t0); Is("hub follow",hw.Calls.Last(),"release hub0/0 True");
  cfg.Save(Tmp("pm-s.json")); var back=Settings.Load(Tmp("pm-s.json")); Is("saved",back.Fans.Count,2); Is("saved mode",back.Fans[1].Mode,FanMode.Auto); Is("saved points",back.Fans[1].Points.Count,4);
  System.IO.File.WriteAllText(Tmp("pm-bad.json"),"{oops"); Is("bad file",Settings.Load(Tmp("pm-bad.json")).Fans.Count,0);
  var ed=new CurveEditor{Floor=30,Points=FanSettings.DefaultCurve(FanKind.Motherboard)}; ed.MovePoint(ed.Points[1],10,0); Is("drag T",ed.Points[1].T,41); Is("drag D",ed.Points[1].D,35);
  // drive temperatures: answers captured from the real drives
  var hdd=new byte[40]; hdd[12]=1; hdd[26]=0x1F; Is("hdd temp",DriveTemps.ParseTemp(hdd),(float?)31);
  hdd[26]=0; hdd[27]=0x80; Is("temp not reported",DriveTemps.ParseTemp(hdd),(float?)null);
  hdd[27]=0; hdd[26]=31; hdd[12]=0; Is("no sensors",DriveTemps.ParseTemp(hdd),(float?)null);
  Is("query failed",DriveTemps.ParseTemp(null),(float?)null); Is("short answer",DriveTemps.ParseTemp(new byte[8]),(float?)null);
  var dd=new byte[40]; dd[16]=24; System.Text.Encoding.ASCII.GetBytes("ST4000 X  ").CopyTo(dd,24); Is("model",DriveTemps.ParseModel(dd),"ST4000 X");
  dd[16]=200; Is("bad model offset",DriveTemps.ParseModel(dd),null);
  var dt=new List<DriveTemp>{new DriveTemp{Model="A",Temp=31},new DriveTemp{Model="B",Temp=25},new DriveTemp{Model="B",Temp=40}};
  Is("find drive",DriveTemps.Find(dt,"a ").Temp,(float?)31); Is("identical drives",DriveTemps.Find(dt,"B"),null); Is("unknown drive",DriveTemps.Find(dt,"C"),null);
  Is("two gpu fans",RealHardware.FanText(1480,1500),"Fans 1480, 1500 RPM"); Is("gpu fans idle",RealHardware.FanText(0,0),"Fans 0, 0 RPM"); Is("one gpu fan",RealHardware.FanText(1480),"Fan 1480 RPM");
  Is("gpu fan missing",RealHardware.FanText(1480,null),"Fans 1480, - RPM"); Is("no gpu fan",RealHardware.FanText(),null); Is("gpu fans unread",RealHardware.FanText(null,null),null);
  // motherboard fan workarounds, against the real LHM classes
  var sent=new List<string>(); Lhm.Control(sent).SetSoftware(60); Is("LHM sends 0 first (workaround still needed)",string.Join(" ",sent),"0 60");
  sent.Clear(); var ctl=Lhm.Control(sent); BoardFan.Take(ctl,60); Is("takeover never sends 0",string.Join(" ",sent),"60");
  BoardFan.Take(ctl,60); BoardFan.Take(ctl,45); Is("speed change",string.Join(" ",sent),"60 45");
  ctl.SetDefault(); BoardFan.Take(ctl,70); Is("retake sends new speed only",string.Join(" ",sent),"60 45 bios 70");
  var md=new byte[8]; var tk=new bool[8]; tk[2]=true;
  Is("handback armed",BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",md,tk),2,30),true); Is("handback bit",(int)md[2],4);
  Is("untaken fan left alone",BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",md,tk),0,30),false); Is("untaken bit",(int)md[0],0);
  md=new byte[8]; Is("other chips left alone",BoardFan.PrepareHandback(Lhm.Chip("NCT6799D",md,tk),2,30),false); Is("other chips bit",(int)md[2],0);
  // LHM's last hand-back write must never be below the pump floor: 30% is 77 of 255
  var hb=new byte[]{0,0,200,0,0,0,0,0}; var hbTaken=new bool[]{true,false,true,false,false,false,false,false};
  BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",new byte[8],hbTaken,hb),0,30); Is("handback never ends on 0",(int)hb[0],77);
  BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",new byte[8],hbTaken,hb),1,30); Is("untaken command left alone",(int)hb[1],0);
  BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",new byte[8],hbTaken,hb),2,75); Is("higher handback command kept",(int)hb[2],200);
  hb[0]=100; BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",new byte[8],hbTaken,hb),0,75); Is("handback uses the cooler's minimum",(int)hb[0],192);
  hb[0]=100; BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",new byte[8],hbTaken,hb),0,100); Is("handback at 100%",(int)hb[0],255);
  hb[0]=0; BoardFan.PrepareHandback(Lhm.Chip("NCT6686D",new byte[8],hbTaken,hb),0,5); Is("handback floor can't go below 30",(int)hb[0],77);
  // drive names, as in File Explorer
  Is("size GB",DriveVolume.Size(369800000000),"344 GB"); Is("size TB cut off",DriveVolume.Size(4000785100800),"3.63 TB"); Is("size 10s",DriveVolume.Size(53687091200),"50.0 GB"); Is("size 1000 GB",DriveVolume.Size(1000L<<30),"0.97 TB"); Is("size 0",DriveVolume.Size(0),"0 bytes");
  var vd=new DriveVolume{Letter="D:",Label="Media",Free=2101000000000,Total=4000785100800}; var vc=new DriveVolume{Letter="C:",Label="",Free=369800000000,Total=1999400000000};
  Is("volume title",vd.Title,"Media (D:)"); Is("unnamed volume",vc.Title,"Local Disk (C:)");
  var tr=new TempReading(); RealHardware.Describe(tr,"Hard drive","ST4000",new[]{vd},"Space used 47%"); Is("drive card title",tr.Title,"Media (D:)"); Is("drive card name",tr.Name,"Hard drive  \u00B7  ST4000"); Is("drive card detail",tr.Detail,"1.91 TB free of 3.63 TB\nSpace used 47%");
  RealHardware.Describe(tr,"Hard drive","ST4000",new[]{vc,vd},null); Is("two volumes",tr.Title+"|"+tr.Detail,"Local Disk (C:), Media (D:)|C: 344 GB free of 1.81 TB\nD: 1.91 TB free of 3.63 TB");
  RealHardware.Describe(tr,"Hard drive","ST4000",null,null); Is("no volume",tr.Title+"|"+tr.Name+"|"+tr.Detail,"Hard drive|ST4000|");
  // CPU sensor off or unreadable: fans follow the GPU
  foreach(float? c in new float?[]{null,0,-5,float.NaN,float.PositiveInfinity}){ string w="cpu "+(c==null?"null":c.ToString());
    Is(w+" falls back to gpu",FanLogic.Pick(TempSource.Hottest,c,70),(float?)70);
    var fc=FanSettings.Default("hub0/0",FanKind.Hub); fc.Mode=FanMode.Curve; Is(w+" same fan speed as gpu only",FanLogic.Decide(fc,FanKind.Hub,new FanState(),c,70,false,t0),FanLogic.Decide(fc,FanKind.Hub,new FanState(),null,70,false,t0)); }
  Is("nan gpu uses cpu",FanLogic.Pick(TempSource.Hottest,60,float.NaN),(float?)60); Is("both unreadable",FanLogic.Pick(TempSource.Hottest,0,float.NaN),(float?)null); Is("very hot is kept",FanLogic.Real(200),(float?)200);
  var hf=FanSettings.Default("hub0/0",FanKind.Hub); hf.Mode=FanMode.Curve; var hs=new FanState(); FanLogic.Decide(hf,FanKind.Hub,hs,60,50,false,t0); int? sw=FanLogic.Decide(hf,FanKind.Hub,hs,null,50,false,t0); Is("cpu switched off mid-run",sw<70&&hs.Note=="",true); int? up=FanLogic.Decide(hf,FanKind.Hub,hs,null,80,false,t0); Is("then follows gpu up",up>sw,true);
  var ol=new OverheatLatch(); for(int i=0;i<3;i++)ol.Update(95,50); ol.Update(float.NaN,50); Is("nan can't jam overheat",ol.Active,false); for(int i=0;i<3;i++)ol.Update(null,90); Is("gpu overheat without cpu",ol.Active,true);
  var pc=TempReading.PausedCpu("X",34,true,false,false); Is("paused card",pc.Paused+"|"+pc.Detail,"True|Load 34%\nSensor off, PawnIO unloaded"); Is("paused for faceit",TempReading.PausedCpu("X",null,true,true,true).Detail,"Load --\nFACEIT running, PawnIO still loaded"); Is("no pawnio",TempReading.PausedCpu("X",5,false,false,false).Detail,"Load 5%\nTemperature needs PawnIO");
  var ph=new Fake{Next=Snap(null,60,0,900)}; Snapshot got=null; var pe=new Engine(ph,new Settings(),Tmp("pm-s2.json"),Tmp("pm-r2.txt"),()=>false); pe.Updated+=x=>got=x; pe.Tick(t0); Is("card shown when off",got.Temps[0].Id=="cpu"&&got.Temps[0].Paused,true);
  ph.Next=Snap(60,60,0,900); ph.Next.DriverActive=true; pe.Tick(t0); Is("no paused card when on",got.Temps.Any(x=>x.Paused),false);
  Is("cpu load",CpuInfo.Percent(75,100),(float?)25); Is("cpu load no time",CpuInfo.Percent(0,0),(float?)null); Is("cpu name",CpuInfo.Clean("AMD Ryzen 9 9900X 12-Core Processor            "),"AMD Ryzen 9 9900X");
  Is("off but loaded",TempReading.PausedCpu("X",5,true,false,true).Detail,"Load 5%\nSensor off, PawnIO still loaded");
  // PawnIO is loaded before the sensors open, and unloaded only after they close
  var dh=new Fake{Next=Snap(null,60,0,900)}; bool dac=false; Snapshot dg=null; var ds=new Settings(); var de=new Engine(dh,ds,Tmp("pm-s3.json"),Tmp("pm-r3.txt"),()=>dac); de.Updated+=x=>dg=x;
  de.UseDriver(true); de.Pump(); Is("load then open",string.Join(",",dh.Calls),"load True,open True"); dh.Calls.Clear();
  de.UseDriver(false); de.Pump(); Is("close then unload",string.Join(",",dh.Calls),"open False,load False"); dh.Calls.Clear();
  dh.Problem="stuck"; de.UseDriver(true); de.Pump(); Is("failed load keeps sensors closed",string.Join(",",dh.Calls),"load True,open False"); dh.Next=Snap(null,60,0,900); de.Tick(t0); Is("problem shown",dg.Warnings.Contains("stuck")+"|"+dg.LoadFailed+"|"+dg.UnloadFailed,"True|True|False");
  dh.Problem=null; de.UseDriver(true); de.Pump(); dh.Next=Snap(null,60,0,900); de.Tick(t0); Is("problem cleared",dg.Warnings.Contains("stuck")+"|"+dg.LoadFailed,"False|False"); dh.Calls.Clear();
  Func<bool,Snapshot> fresh=l=>{var x=Snap(null,60,0,900);x.DriverInstalled=true;x.DriverLoaded=l;return x;}; string da=null; int dn=0; de.Alert+=m=>{da=m;dn++;};
  dac=true; for(int i=0;i<9;i++){dh.Next=fresh(true);de.Tick(t0);} Is("faceit: nothing touched",dh.Calls.Count,0); Is("faceit: told once",dn,1); Is("faceit: asks",DriverBanner.Choose(dg,false),DriverPrompt.Faceit); Is("faceit: dismissed",DriverBanner.Choose(dg,true),DriverPrompt.None);
  de.UseDriver(false); de.Pump(); Is("user unloads during faceit",string.Join(",",dh.Calls),"open False,load False"); dh.Next=fresh(false); de.Tick(t0); Is("unloaded: no banner",DriverBanner.Choose(dg,false),DriverPrompt.None); Is("unloaded: card",dg.Temps[0].Detail,"Load --\nFACEIT running, PawnIO not in use");
  string res="?"; dh.Loaded=true; dh.Problem="stuck"; de.UseDriver(false,x=>res=x); de.Pump(); dh.Next=fresh(true); de.Tick(t0); Is("stuck: reported",res,"stuck"); Is("stuck unload is not a failed load",dg.LoadFailed,false); Is("stuck: badge can't be dismissed",DriverBanner.Choose(dg,true),DriverPrompt.StillLoaded); Is("stuck: card",dg.Temps[0].Detail,"Load --\nFACEIT running, PawnIO still loaded");
  dh.Next=fresh(false); de.Tick(t0); dh.Next=fresh(true); de.Tick(t0); Is("badge clears once solved",dg.UnloadFailed,false);
  // app started while FACEIT runs and PawnIO is unloaded: wait, then load when FACEIT closes
  var wh=new Fake{Next=fresh(false)}; bool wac=true; var we=new Engine(wh,new Settings{UseDriver=true},Tmp("pm-s4.json"),Tmp("pm-r4.txt"),()=>wac); we.Start(); System.Threading.Thread.Sleep(300); we.Dispose(); Is("waits for faceit",string.Join(",",wh.Calls),"open False");
  wh=new Fake{Next=fresh(true),Loaded=true}; we=new Engine(wh,new Settings{UseDriver=true},Tmp("pm-s4.json"),Tmp("pm-r4.txt"),()=>wac); we.Start(); System.Threading.Thread.Sleep(300); we.Dispose(); Is("already loaded: sensors open",string.Join(",",wh.Calls),"load True,open True");
  Is("pawnio users",PawnUsers.Join(PawnUsers.Names(new[]{"hwinfo64","HWiNFO32","explorer","FanControl","OCCT"})),"Fan Control, HWiNFO and OCCT"); Is("no pawnio users",PawnUsers.Names(new[]{"explorer"}).Length,0);
  // closing: a normal program closes by itself, one without windows is left for the user to decide
  var quiet=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe","-n 20 127.0.0.1"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true}); var list=new List<System.Diagnostics.Process>{quiet};
  var left=PawnUsers.AskToClose(list,300); Is("never force closed by itself",left.Count==1&&!quiet.HasExited,true); PawnUsers.ForceClose(left); Is("force close",quiet.HasExited,true);
  // memory
  var c5=new RamModule{Maker="Unknown",Part="CMK64GX5M2B5600C40",Bytes=32L<<30,Speed=4800,Type=34}; var k4=new RamModule{Maker="Kingston",Part="KF1",Bytes=16L<<30,Speed=3200,Type=26};
  var rc=RamInfo.Card(new[]{c5,c5},41,false,26.34,63.2); Is("ram name",rc.Name,"Corsair CMK64GX5M2B5600C40"); Is("ram detail",rc.Detail,"64 GB (2 x 32 GB)   DDR5-4800 (5600 max)\nLoad 42%   26.3 of 63.2 GB"); Is("ram temp",rc.Temp,(float?)41);
  rc=RamInfo.Card(new[]{c5,c5},41,true,1,2); Is("ram paused",rc.Paused+"|"+rc.Temp,"True|"); Is("mixed ram",RamInfo.Name(new[]{c5,k4})+"|"+RamInfo.Spec(new[]{k4,c5}),"Mixed modules|48 GB (2 modules)   DDR4-3200"); Is("ram unknown",RamInfo.Card(new RamModule[0],null,false,0,0).Detail,"Load --");
  // the crash of 2026-12-30: a memory object cleaned up after its PawnIO connection was closed
  var ramLib=typeof(RAMSPDToolkit.SPD.SPDAccessor).Assembly; var priv=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
  var bus=(RAMSPDToolkit.I2CSMBus.SMBusPawnIO)typeof(RAMSPDToolkit.I2CSMBus.SMBusPawnIO).GetConstructors(priv|System.Reflection.BindingFlags.Public)[0].Invoke(new object[]{new DeadModule(),default(RAMSPDToolkit.I2CSMBus.Interop.PawnIO.PawnIOSMBusIdentifier)});
  object closed=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(LibreHardwareMonitor.Hardware.Computer).Assembly.GetType("LibreHardwareMonitor.RAMSPDToolkitDriver+PawnIOModule"));
  typeof(RAMSPDToolkit.I2CSMBus.SMBusPawnIO).GetField("<PawnIO>k__BackingField",priv).SetValue(bus,closed);
  foreach(var at in ramLib.GetTypes().Where(x=>!x.IsAbstract&&typeof(RAMSPDToolkit.SPD.SPDAccessor).IsAssignableFrom(x)&&x.Name.StartsWith("DDR5"))){
   object acc=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(at); GC.SuppressFinalize(acc); typeof(RAMSPDToolkit.SPD.SPDAccessor).GetField("_Bus",priv).SetValue(acc,bus);
   Func<string> clean=()=>{try{typeof(RAMSPDToolkit.SPD.SPDAccessor).GetMethod("Finalize",priv).Invoke(acc,null);return "ok";}catch(System.Reflection.TargetInvocationException x){return x.InnerException.GetType().Name;}};
   Is("crash reproduced "+at.Name,clean(),"NullReferenceException"); PawnDriver.Retire(bus); Is("late cleanup is harmless "+at.Name,clean(),"ok");
  }
  // minimize choice: old settings files don't have it, and it survives a save
  System.IO.File.WriteAllText(Tmp("pm-s5.json"),"{\"UseDriver\":true,\"ShowEmpty\":true,\"Fans\":[]}"); var ms=Settings.Load(Tmp("pm-s5.json")); Is("minimize: taskbar by default",ms.MinimizeToTray+"|"+ms.UseDriver,"False|True");
  var me=new Engine(new Fake{Next=Snap(null,60,0,900)},ms,Tmp("pm-s5.json"),Tmp("pm-r5.txt"),()=>false); me.MinimizeToTray(true); me.Pump(); Is("minimize: saved",Settings.Load(Tmp("pm-s5.json")).MinimizeToTray,true);
  // memory speed: what it runs at first, the rated speed only when that is higher
  Is("live speed",RamInfo.Live(5600,4800)+"|"+RamInfo.Live(0,4800),"5600|4800");
  foreach(var rp in new[]{"CMK64GX5M2B5600C40=5600","CMH32GX5M2E6000Z36=6000","CMK16GX4M2B3200C16=3200","F5-6000J3038F16G=6000","F4-3600C16-8GVK=3600","KF560C36BBEK2-32=6000","KF432C16BB/8=3200","CP32G60C40U5B=6000","CT16G56C46U5=5600","M425R2GA3BB0-CWMOD=0","Unknown=0","=0"}) Is("rated "+rp,rp.Split('=')[0]+"="+RamInfo.Rated(rp.Split('=')[0]),rp);
  var fast=new RamModule{Maker="",Part=c5.Part,Bytes=c5.Bytes,Speed=5600,Type=34}; Is("at rated speed",RamInfo.Spec(new[]{fast,fast}),"64 GB (2 x 32 GB)   DDR5-5600"); fast.Speed=6000; Is("above rated speed",RamInfo.Spec(new[]{fast,fast}),"64 GB (2 x 32 GB)   DDR5-6000");
  fast.Speed=5586; Is("rounded speed",RamInfo.Spec(new[]{fast,fast}),"64 GB (2 x 32 GB)   DDR5-5586"); Is("speed stays when paused",RamInfo.Card(new[]{c5,c5},null,true,1,2).Detail.StartsWith("64 GB (2 x 32 GB)   DDR5-4800 (5600 max)"),true); Is("one unknown module",RamInfo.Spec(new[]{c5,k4}).Contains("max"),false);
  // DDR4
  var d4=new RamModule{Maker="Unknown",Part="CMK16GX4M2B3200C16",Bytes=8L<<30,Speed=2133,Type=26}; Is("ddr4 below rated",RamInfo.Name(new[]{d4,d4})+"|"+RamInfo.Spec(new[]{d4,d4}),"Corsair CMK16GX4M2B3200C16|16 GB (2 x 8 GB)   DDR4-2133 (3200 max)"); d4.Speed=3200; Is("ddr4 at rated",RamInfo.Spec(new[]{d4,d4}),"16 GB (2 x 8 GB)   DDR4-3200");
  foreach(var rp in new[]{"HX432C16FB3/8=3200","HX426C16FB3/8=2666","KF437C19BB1A/8=3733","BL8G32C16U4B=3200","BLM16G44C19U4B=4400","CT16G4DFD832A=0"}) Is("rated "+rp,rp.Split('=')[0]+"="+RamInfo.Rated(rp.Split('=')[0]),rp);
  Is("no sensor",RamInfo.Card(new[]{d4},null,false,1,2,true).NoSensor,true); Is("paused is not no sensor",RamInfo.Card(new[]{d4},null,true,1,2,true).NoSensor,false);
  // minimum speeds: a preset or a user can raise the limit, nothing can lower it
  Func<int,FanMode,int,int?> mn=(min,mode,fx)=>{var q=FanSettings.Default("x",FanKind.Motherboard);q.MinDuty=min;q.Mode=mode;q.Fixed=fx;return FanLogic.Decide(q,FanKind.Motherboard,new FanState(),35,35,false,t0);};
  Is("min unset",mn(0,FanMode.Fixed,10),(int?)30); Is("min can't be lowered",mn(5,FanMode.Fixed,10),(int?)30); Is("min negative",mn(-50,FanMode.Fixed,10),(int?)30); Is("min raised, fixed",mn(75,FanMode.Fixed,40),(int?)75); Is("min raised, curve",mn(75,FanMode.Curve,40),(int?)75); Is("min 99 still controlled",mn(99,FanMode.Curve,40),(int?)99); Is("min 100 is left to the BIOS",mn(100,FanMode.Fixed,100)+"|"+mn(400,FanMode.Curve,40),"|");
  var lost=FanSettings.Default("x",FanKind.Motherboard); lost.Mode=FanMode.Curve; lost.MinDuty=90; Is("min beats the 70% hold",FanLogic.Decide(lost,FanKind.Motherboard,new FanState(),null,null,false,t0),(int?)90);
  Is("presets never below 30",CoolerModel.All.All(x=>x.Min>=30&&x.Min<=100&&(x.Note!=null||x.Other)),true); Is("unknown model is careful",CoolerModel.Find(Device.Aio,"no such cooler").Min,100);
  var sd=FanSettings.Default("x",FanKind.Motherboard); sd.Device=Device.Aio; sd.Model="DeepCool LS720"; sd.MinDuty=100; sd.Fixed=40; using(var dlg=new SetupDialog(sd,"CPU Fan")){var setupOut=dlg.Result(); Is("setup keeps choices",setupOut.Device+"|"+setupOut.Model+"|"+setupOut.MinDuty+"|"+setupOut.Fixed,"Aio|DeepCool LS720|100|100");}
  sd=FanSettings.Default("x",FanKind.Motherboard); sd.Device=Device.Aio; sd.Model=CoolerModel.OtherAio; sd.MinDuty=45; using(var dlg=new SetupDialog(sd,"CPU Fan")) Is("setup keeps own number",dlg.Result().MinDuty,45); sd.MinDuty=5; using(var dlg=new SetupDialog(sd,"CPU Fan")) Is("setup refuses 5%",dlg.Result().MinDuty,30);
  using(var dlg=new SetupDialog(FanSettings.Default("x",FanKind.Motherboard),"CPU Fan")){var setupOut=dlg.Result(); Is("setup untouched",setupOut.Device+"|"+setupOut.MinDuty+"|"+setupOut.Label,"NotSet|0|");}
  var sf=new Settings(); sf.Fans.Add(sd); sf.Save(Tmp("pm-s6.json")); var sb=Settings.Load(Tmp("pm-s6.json")).Fans[0]; Is("setup saved",sb.Device+"|"+sb.Model,"Aio|"+CoolerModel.OtherAio);
  // setup window: names, optional model and the row text
  string hdr="Motherboard cpu fan"; using(var dlg=new SetupDialog(FanSettings.Default("x",FanKind.Motherboard),hdr)){
   dlg.Pick(Device.Aio); Is("name: AIO",dlg.NameText,"AIO"); dlg.Pick(Device.Fan); Is("name: back for fan",dlg.NameText,hdr); dlg.Pick(Device.Aio); dlg.Pick(Device.NotSet); Is("name: back for not sure",dlg.NameText,hdr);
   dlg.NameText="My cooler"; dlg.Pick(Device.Aio); dlg.Pick(Device.Fan); Is("name: own name kept",dlg.NameText,"My cooler"); dlg.NameText=" "; dlg.Pick(Device.Aio); Is("name: cleared fills again",dlg.NameText,"AIO");
   dlg.Pick(CoolerModel.OtherAio); dlg.CustomText=" Corsair iCUE H150i "; Is("custom aio model",HeaderText.Device(dlg.Result()),"Corsair iCUE H150i"); dlg.Pick("DeepCool LS720"); Is("preset drops custom model",dlg.Result().CustomModel+"|"+HeaderText.Device(dlg.Result()),"|DeepCool LS720");
   dlg.Pick(Device.Fan); dlg.CustomText=""; Is("model stays optional",HeaderText.Device(dlg.Result()),"Fan"); }
  var saved=FanSettings.Default("x",FanKind.Motherboard); saved.Device=Device.Aio; saved.Label="AIO"; saved.Model="Arctic Liquid Freezer III Pro 240 / 360"; saved.MinDuty=30; using(var dlg=new SetupDialog(saved,hdr)){dlg.Pick(Device.Fan); Is("name: saved AIO resets too",dlg.Result().Label,null);}
  string rowDot="  \u00B7  "; Is("row: bios",HeaderText.Summary(saved,FanKind.Motherboard),saved.Model+rowDot+"Controlled by BIOS (30% app floor)"); saved.Mode=FanMode.Fixed; Is("row: fixed",HeaderText.Summary(saved,FanKind.Motherboard),saved.Model+rowDot+"Min 30% safety floor"); saved.Mode=FanMode.Curve; Is("row: curve",HeaderText.Summary(saved,FanKind.Motherboard),saved.Model+rowDot+"Min 30% safety floor"+rowDot+"Follows CPU");
  var plain=FanSettings.Default("x",FanKind.Motherboard); Is("row: not set up",HeaderText.Summary(plain,FanKind.Motherboard),""); plain.Device=Device.Fan; plain.Mode=FanMode.Fixed; plain.MinDuty=40; Is("row: fan without model",HeaderText.Summary(plain,FanKind.Motherboard),"Fan"+rowDot+"Min 40% safety floor"); plain.CustomModel="Noctua NF-A12x25"; Is("custom model copied",plain.Copy().CustomModel,"Noctua NF-A12x25");
  // each cooler's own minimum is used, and a cooler that needs 100% is never driven
  foreach(var pm in CoolerModel.All.Where(x=>!x.Other)) foreach(var kindMode in new[]{FanMode.Fixed,FanMode.Curve}){ var ps=FanSettings.Default("mbX",FanKind.Motherboard); ps.Device=pm.Kind; ps.Model=pm.Name; ps.Mode=kindMode; ps.Fixed=10; ps.MinDuty=0;
    var pd=FanLogic.Decide(ps,FanKind.Motherboard,new FanState(),35,35,false,t0); Is("preset floor "+pm.Name+" "+kindMode,pd==null?pm.Min==100:pm.Min<100&&pd>=pm.Min&&FanLogic.Floor(ps,FanKind.Motherboard)==pm.Min,true);
    Is("too hot "+pm.Name+" "+kindMode,FanLogic.Decide(ps,FanKind.Motherboard,new FanState(),95,35,true,t0),pm.Min==100?(int?)null:100); }
  var only=FanSettings.Default("x",FanKind.Motherboard); only.Device=Device.Aio; only.Model="DeepCool LS720"; only.Mode=FanMode.Fixed;
  Is("100% loses its mode",FanLogic.Allowed(only,FanKind.Motherboard).Mode+"|"+only.Mode,"Untouched|Fixed"); Is("row: needs 100%",HeaderText.Summary(only,FanKind.Motherboard),"DeepCool LS720"+rowDot+"Controlled by BIOS (needs 100%)");
  only.Device=Device.NotSet; only.Model=null; only.MinDuty=100; Is("hub fans keep their modes",FanLogic.BiosOnly(only,FanKind.Hub),false);
  using(var dlg=new SetupDialog(plain,hdr)){ dlg.Pick(Device.Aio); dlg.Pick("DeepCool LS720"); Is("setup 100% leaves it to the BIOS",dlg.Result().Mode,FanMode.Untouched); Is("setup says why",dlg.NoteText.Contains("won't offer a fixed speed"),true);
    dlg.Pick(CoolerModel.OtherAio); dlg.Lowest=60; Is("setup lower number",dlg.NoteText.Contains("won't offer")+"|"+dlg.NoteText.Contains("lower than 60%")+"|"+dlg.Result().Mode,"False|True|Fixed"); dlg.Pick("TRYX Panorama SE 360"); Is("setup 80% keeps control",dlg.Result().Mode+"|"+dlg.Result().MinDuty,"Fixed|80"); }
  // the model lists
  foreach(var kindOf in new[]{Device.Aio,Device.Air,Device.Fan}){ var listed=CoolerModel.Of(kindOf); Is("list "+kindOf+": one Another, last",listed.Count(x=>x.Other)+"|"+listed.Last().Other,"1|True"); var names0=listed.Where(x=>!x.Other).Select(x=>x.Name).ToList(); Is("list "+kindOf+": sorted, no doubles",string.Join("|",names0),string.Join("|",names0.Distinct().OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)));
    foreach(var lm in listed){ var ls=FanSettings.Default("mbX",FanKind.Motherboard); ls.Mode=FanMode.Fixed; ls.Fixed=60; FanSettings lr; using(var dlg=new SetupDialog(ls,hdr)){ dlg.Pick(kindOf); dlg.Pick(lm.Name); lr=dlg.Result(); } bool typeless=lm.Other&&kindOf!=Device.Aio; Is("choose "+lm.Name,lr.Device+"|"+lr.Model+"|"+lr.MinDuty+"|"+lr.Mode,kindOf+"|"+(typeless?null:lm.Name)+"|"+lm.Min+"|"+(lm.Min==100?FanMode.Untouched:FanMode.Fixed)); using(var dlg=new SetupDialog(lr,hdr)){ var lr2=dlg.Result(); Is("reopen "+lm.Name,lr2.Device+"|"+lr2.Model+"|"+lr2.MinDuty,lr.Device+"|"+lr.Model+"|"+lr.MinDuty); } } }
  var makers=new[]{"antec.com=Antec","support.arctic.de=Arctic","arctic.de=Arctic","bequiet.com=be quiet!","coolermaster.com=Cooler Master","deepcool.com=DeepCool","gamdias.com=Gamdias","storage-asset.msi.com=MSI","phanteks.com=Phanteks","tryx.com=TRYX","thermalright.com=Thermalright","corsair.com=Corsair"};
  Is("every model has its own maker's page",string.Join(",",CoolerModel.All.Where(x=>!x.Other&&!makers.Any(k0=>(x.Source??"").StartsWith(k0.Split('=')[0]+"/")&&x.Name.StartsWith(k0.Split('=')[1]+" "))).Select(x=>x.Name)),"");
  Func<Device,string,int,int> flr=(d0,m0,own)=>{ var q=FanSettings.Default("x",FanKind.Motherboard); q.Device=d0; q.Model=m0; q.MinDuty=own; return FanLogic.Floor(q,FanKind.Motherboard); };
  Is("fan preset raises, own number raises more",flr(Device.Fan,"Phanteks T30, switch on Hybrid",0)+" "+flr(Device.Fan,"Phanteks T30, switch on Hybrid",70)+" "+flr(Device.Fan,"Phanteks T30, switch on Hybrid",35),"55 70 55"); Is("a preset only counts for its own kind",flr(Device.Fan,"DeepCool LS720",0)+" "+flr(Device.NotSet,"DeepCool LS720",0),"30 30");
  var hybrid=FanSettings.Default("x",FanKind.Motherboard); using(var dlg=new SetupDialog(hybrid,hdr)){ dlg.Pick(Device.Fan); dlg.Pick("Phanteks T30, switch on Hybrid"); dlg.TypeLowest("35"); Is("a fan preset's limit can't be typed lower",dlg.Result().MinDuty,55); dlg.TypeLowest("65"); Is("but higher",dlg.Result().MinDuty,65); dlg.Pick(Device.Aio); dlg.Pick("Arctic Liquid Freezer III Pro 240 / 360"); Is("switching kinds resets the limit",dlg.Result().MinDuty,30); dlg.Pick(Device.NotSet); Is("back to not sure",dlg.Result().Model+"|"+dlg.Result().MinDuty,"|0"); }
  var oldFan=Settings.Parse("{\"Fans\":[{\"Id\":\"mb/1\",\"Mode\":2,\"Fixed\":45,\"Device\":1,\"CustomModel\":\"My fan\",\"MinDuty\":40}]}").Fans[0]; using(var dlg=new SetupDialog(oldFan,hdr)){ var or=dlg.Result(); Is("fans set up before keep everything",or.Device+"|"+or.Model+"|"+or.CustomModel+"|"+or.MinDuty+"|"+or.Fixed+"|"+HeaderText.Device(or),"Fan||My fan|40|45|My fan"); }
  Is("button text",MainWindow.DriverText(true,false).Split(':')[1]+MainWindow.DriverText(true,true).Split(':')[1]+MainWindow.DriverText(false,true).Split(':')[1]," on try again off");
  Is("direct enable, unknown device",PawnDriver.EnableDirect(@"ROOT\PCMONITOR_NO_SUCH\0000"),13); // CR_NO_SUCH_DEVNODE
  // 1. one copy only
  string one="PcMonitorTest"+System.Diagnostics.Process.GetCurrentProcess().Id;
  using(var firstCopy=new SingleInstance(one)){ int shows=0; firstCopy.Listen(()=>{shows++;firstCopy.Confirm();}); bool? came=null,took=null;
    var th=new System.Threading.Thread(()=>{using(var second=new SingleInstance(one)){took=second.First;came=second.AskToShow(5000);took|=second.First;}}); th.Start(); th.Join(); Is("second launch shows the first",came+"|"+took+"|"+shows,"True|False|1");
    th=new System.Threading.Thread(()=>{using(var second=new SingleInstance(one))came=second.AskToShow(5000);}); th.Start(); th.Join(); Is("and again",came+"|"+shows,"True|2"); }
  var hold=new System.Threading.ManualResetEvent(false); var ready=new System.Threading.ManualResetEvent(false); bool? late=null,lateFirst=null;
  var closing=new System.Threading.Thread(()=>{using(new SingleInstance(one+"b")){ready.Set();hold.WaitOne();}}); closing.Start(); ready.WaitOne();
  using(var second=new SingleInstance(one+"b")){ late=second.AskToShow(200); Is("no answer",late+"|"+second.First,"False|False"); }
  var takes=new System.Threading.Thread(()=>{using(var second=new SingleInstance(one+"b")){late=second.AskToShow(5000);lateFirst=second.First;}}); takes.Start(); System.Threading.Thread.Sleep(100); hold.Set(); takes.Join(); closing.Join(); Is("takes over from a closing copy",late+"|"+lateFirst,"False|True");
  Is("message: taskbar",SingleInstance.NoAnswer(false).Contains("taskbar")&&!SingleInstance.NoAnswer(false).Contains("clock"),true); Is("message: tray",SingleInstance.NoAnswer(true).Contains("clock")&&!SingleInstance.NoAnswer(true).Contains("taskbar"),true);
  // 2. window size and place
  Func<int,int,float,string> pre=(w,hh,s)=>{var z=WindowFit.Preset(new System.Drawing.Size(w,hh),s);return z.Width+"x"+z.Height;};
  Is("preset 1440p",pre(2560,1392,1),"1740x640"); Is("preset 1080p",pre(1920,1032,1),"1740x640"); Is("preset 1080p at 125%",pre(1920,1020,1.25f),"1532x640"); Is("preset 1080p at 150%",pre(1920,1008,1.5f),"1080x624"); Is("preset laptop",pre(1366,728,1),"1080x680"); Is("preset small",pre(1366,728,1.5f),"890x437");
  var areas=new List<System.Drawing.Rectangle>{new System.Drawing.Rectangle(0,0,2560,1392),new System.Drawing.Rectangle(-1920,357,1920,1032)}; Func<System.Drawing.Rectangle,int> at96=x=>96;
  var wp=new WindowPlace{X=-1500,Y=400,Width=1200,Height=700,Dpi=96}; Is("place: second monitor",WindowFit.Restore(wp,areas,at96),(System.Drawing.Rectangle?)new System.Drawing.Rectangle(-1500,400,1200,700));
  Is("place: monitor unplugged",WindowFit.Restore(wp,areas.Take(1).ToList(),at96),(System.Drawing.Rectangle?)null); Is("place: none saved",WindowFit.Restore(null,areas,at96),(System.Drawing.Rectangle?)null);
  wp=new WindowPlace{X=100,Y=-400,Width=1200,Height=700,Dpi=96}; Is("place: title bar above the screen",WindowFit.Restore(wp,areas,at96),(System.Drawing.Rectangle?)null);
  wp=new WindowPlace{X=0,Y=0,Width=9000,Height=5000,Dpi=96}; Is("place: too big is cut",WindowFit.Restore(wp,areas,at96).Value.Size,new System.Drawing.Size(2574,1399)); wp.Width=-5; Is("place: nonsense",WindowFit.Restore(wp,areas,at96),(System.Drawing.Rectangle?)null); wp.Width=1200; wp.X=int.MinValue; Is("place: nonsense position",WindowFit.Restore(wp,areas,at96),(System.Drawing.Rectangle?)null);
  wp=new WindowPlace{X=10,Y=10,Width=1000,Height=600,Dpi=96}; Is("place: scaling changed",WindowFit.Restore(wp,areas,x=>144).Value.Size,new System.Drawing.Size(1500,900));
  // the chosen size comes back after a monitor it doesn't fit on
  var want=System.Drawing.Size.Empty; var fitd=System.Drawing.Size.Empty; var small=new System.Drawing.Size(1920,1020); var wideA=new System.Drawing.Size(2560,1392); Func<int,int,System.Drawing.Size> sz=(szW,szH)=>new System.Drawing.Size(szW,szH);
  for(int i=0;i<50;i++){ var l=WindowFit.Land(sz(2195,849),1.25f,small,ref want,fitd); fitd=WindowFit.Plain(l,1.25f); if(i%49==0) Is("land: shrinks only the width",l+"|"+want,sz(1934,849)+"|"+sz(1756,679)); l=WindowFit.Land(sz(1547,679),1,wideA,ref want,fitd); if(i%49==0) Is("land: back to the chosen size",l+"|"+want.IsEmpty,sz(1756,679)+"|True"); }
  WindowFit.Land(sz(2195,849),1.25f,small,ref want,fitd); Is("land: resized there by hand",WindowFit.Land(sz(1200,700),1,wideA,ref want,sz(1547,679))+"|"+want.IsEmpty,sz(1200,700)+"|True"); Is("land: fits, unchanged",WindowFit.Land(sz(1250,875),1.25f,small,ref want,fitd)+"|"+want.IsEmpty,sz(1250,875)+"|True");
  // shrink to fit: frames are rough numbers for each scaling
  Func<int,int,int,int,int,int> fd=(mon,aw,ah,cw,ch)=>WindowFit.FitDpi(mon,sz(aw,ah),sz(16*mon/96,39*mon/96),sz(cw,ch),6,3);
  Is("fit: 1080p sizes",string.Join(" ",new[]{96,120,144,168,192}.Select(x=>fd(x,1920,1080-x/2,1756,679))),"96 120 120 120 119"); Is("fit: big screen keeps Windows' scaling",fd(144,3840,2088,1756,679)+" "+fd(96,2560,1392,1756,679),"144 96");
  Is("fit: never above Windows or below 100%",Enumerable.Range(0,400).All(x=>{int mon=96+24*(x%8); int got9=fd(mon,800+x*7,500+x*4,900+x*5,520+x*2); return got9>=96&&got9<=mon;}),true); Is("fit: laptop, two rows",fd(120,1366,728,1756,679),96); Is("fit: narrow layout",fd(144,1920,1008,1096,819)<144,true);
  Is("start: same as last time",WindowFit.StartDpi(new WindowPlace{Dpi=96,MonitorDpi=Dpi.At(areas[0]),Width=1756,Height=679},areas[0],true),96);
  Is("old settings shrink",Settings.Parse("{\"Fans\":[]}").ShrinkToFit+"|"+Settings.Parse("{\"ShrinkToFit\":false}").ShrinkToFit,"True|False");
  // a size per monitor
  var perMon=new List<MonitorSize>(); var plugged=new[]{"A","B","C","D"}; Func<string> order=()=>string.Join(" ",perMon.Select(x=>x.Id+x.Width));
  MonitorSizes.Keep(perMon,"A",sz(1756,679),plugged); MonitorSizes.Keep(perMon,"B",sz(1200,700),plugged); MonitorSizes.Keep(perMon,"A",sz(1500,679),plugged); Is("sizes: one per monitor",order(),"B1200 A1500");
  Is("sizes: found",MonitorSizes.Get(perMon,"B")+"|"+MonitorSizes.Get(perMon,"X").IsEmpty,sz(1200,700)+"|True"); Is("sizes: visit counts as use",MonitorSizes.Use(perMon,"B")+"|"+MonitorSizes.Use(perMon,"B")+"|"+MonitorSizes.Use(perMon,"X")+"|"+order(),"True|False|False|A1500 B1200");
  MonitorSizes.Keep(perMon,"C",sz(1000,600),plugged); MonitorSizes.Keep(perMon,"D",sz(1100,600),plugged); Is("sizes: a 4th drops the oldest",order(),"B1200 C1000 D1100");
  MonitorSizes.Keep(perMon,"E",sz(900,600),new[]{"B","C","E"}); Is("sizes: unplugged goes first",order(),"B1200 C1000 E900");
  Is("sizes: repaired",string.Join(" ",Settings.Parse("{\"Sizes\":[null,{\"Id\":\"A\",\"Width\":900,\"Height\":600},{\"Id\":\"\",\"Width\":900,\"Height\":600},{\"Id\":\"B\",\"Width\":-5,\"Height\":600},{\"Id\":\"C\",\"Width\":900,\"Height\":600},{\"Id\":\"D\",\"Width\":900,\"Height\":600},{\"Id\":\"A\",\"Width\":950,\"Height\":600},{\"Id\":\"E\",\"Width\":900,\"Height\":600}]}").Sizes.Select(x=>x.Id+x.Width)),"D900 A950 E900");
  Is("sizes: old settings",Settings.Parse("{\"Fans\":[]}").SizePerMonitor+"|"+Settings.Parse("{\"Sizes\":null}").Sizes.Count,"True|0"); Is("sizes: every monitor has its own ID",System.Windows.Forms.Screen.AllScreens.Select(x=>MonitorSizes.IdOf(x)).Distinct().Count(),System.Windows.Forms.Screen.AllScreens.Length);
  var sset=new Settings{SizePerMonitor=false}; sset.Sizes.Add(new MonitorSize{Id="A",Width=900,Height=600}); string sfile=Tmp("pm-sizes.json"); sset.Export(sfile); var sback=Settings.Parse(System.IO.File.ReadAllText(sfile)); Is("sizes: not exported, switch is",sback.Sizes.Count+"|"+sback.SizePerMonitor+"|"+sset.Sizes.Count,"0|False|1");
  var smine=new Settings(); smine.Sizes.Add(new MonitorSize{Id="M",Width=901,Height=600}); var splan=smine.PlanImport(System.IO.File.ReadAllText(sfile),new string[0]); smine.Use(splan); Is("sizes: kept on import",smine.Sizes.Single().Id+smine.SizePerMonitor,"MFalse");
  // the zoom behaviour goes through the saved size without losing it: a monitor smaller than the saved size only shrinks the window
  want=fitd=sz(1756,679); Is("sizes: cut to the screen",WindowFit.Land(sz(1756,679),1,sz(1280,680),ref want,fitd)+"|"+want,sz(1294,679)+"|"+sz(1756,679));
  Look.Scale=1; using(var mw=new MainWindow(new Engine(new DemoHardware(),new Settings(),Tmp("pm-u.json"),Tmp("pm-u.txt"),null),new Settings(),true,false,"2.2.0")){ string silent="",wide1=""; int entries=0; Action<System.Windows.Forms.ToolStripItemCollection> check=null; check=c=>{ foreach(System.Windows.Forms.ToolStripItem it in c){ var mi=it as System.Windows.Forms.ToolStripMenuItem; if(mi==null) continue; entries++; if(string.IsNullOrEmpty(mi.ToolTipText)) silent+=mi.Text; else if(mi.ToolTipText.Split('\n').Any(x=>x.Length>70)) wide1+=mi.Text; check(mi.DropDownItems); } };
    check(((System.Windows.Forms.ContextMenuStrip)typeof(MainWindow).GetField("_menu",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(mw)).Items); Is("every option is explained",entries+silent+wide1,"15"); }
  // the guides: every page, picture and heading that is linked to exists, also those the Help menu opens
  string docRoot=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..")); Func<string,string> docText=x=>System.IO.File.ReadAllText(System.IO.Path.Combine(docRoot,x)); Is("help pages exist",string.Join(",",Guide.Pages.Concat(new[]{Guide.Offline}).Where(x=>!System.IO.File.Exists(System.IO.Path.Combine(docRoot,x)))),"");
  Func<string,HashSet<string>> docHeads=x=>new HashSet<string>(docText(x).Split('\n').Where(l0=>l0.StartsWith("#")).Select(l0=>new string(l0.TrimStart('#').Trim().ToLowerInvariant().Where(ch=>char.IsLetterOrDigit(ch)||ch==' '||ch=='-').ToArray()).Replace(' ','-')));
  string docDead=""; int docLinks=0; foreach(string docPage in new[]{"README.md"}.Concat(new[]{"lib/README.md","PRESETS.md"}).Concat(System.IO.Directory.GetFiles(System.IO.Path.Combine(docRoot,"docs"),"*.md").Select(x=>"docs/"+System.IO.Path.GetFileName(x)))) foreach(System.Text.RegularExpressions.Match docLink in System.Text.RegularExpressions.Regex.Matches(docText(docPage),"(?:\\]\\(|src=\"|href=\")([^)\"]+)")){
    string docTo=docLink.Groups[1].Value; if(docTo.StartsWith("http")) continue; docLinks++; var docCut=docTo.Split('#'); string docGoal=docCut[0].Length==0?docPage:System.IO.Path.Combine(System.IO.Path.GetDirectoryName(docPage),docCut[0]); if(!System.IO.File.Exists(System.IO.Path.Combine(docRoot,docGoal))||(docCut.Length>1&&!docHeads(docGoal).Contains(docCut[1]))) docDead+=docPage+" > "+docTo+"; "; }
  Is("guide links work",docDead+(docLinks>40),"True");
  // zooming one monitor in and out: its saved size is neither used nor changed above 100%, and comes back at 100%
  foreach(bool keepOn in new[]{true,false}) using(var mw=new MainWindow(new Engine(new DemoHardware(),new Settings(),Tmp("pm-u.json"),Tmp("pm-u.txt"),null),new Settings{ShrinkToFit=false,SizePerMonitor=keepOn},true,false,"2.2.0")){ var fld=typeof(MainWindow).GetField("_sizes",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance); Func<string> heldSizes=()=>string.Join(" ",((List<MonitorSize>)fld.GetValue(mw)).Select(x=>x.Width+"x"+x.Height)); string tag=keepOn?"":" (off)";
    mw.ShowInTaskbar=false; mw.Show(); mw.Location=new System.Drawing.Point(60,60); Is("starts with nothing saved"+tag,heldSizes(),""); Ui.Pull(mw,1210,690); Is("pulled at 100%"+tag,heldSizes(),keepOn?"1210x690":"");
    foreach(int dpi in new[]{120,144}){ Ui.Move(mw,dpi,new System.Drawing.Rectangle(60,60,1210*dpi/96,690*dpi/96)); Ui.Wait(300); Is("zoomed to "+dpi+tag,mw.Width,1210*dpi/96); Ui.Pull(mw,1500,860); Is("pulled at "+dpi+tag,heldSizes(),keepOn?"1210x690":""); Ui.Move(mw,96,new System.Drawing.Rectangle(60,60,1000,573)); Ui.Wait(300); if(keepOn) Is("size back after "+dpi,mw.Size,sz(1210,690)); else { Is("off: the last size comes along after "+dpi,Math.Abs(mw.Width-1500*96/dpi)<=2,true); Ui.Pull(mw,1210,690); } }
    mw.WindowState=System.Windows.Forms.FormWindowState.Maximized; Ui.Wait(900); mw.WindowState=System.Windows.Forms.FormWindowState.Normal; Ui.Wait(900); Is("maximizing isn't a size"+tag,heldSizes(),keepOn?"1210x690":""); ((System.Windows.Forms.ToolStripMenuItem)typeof(MainWindow).GetField("_reset",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(mw)).PerformClick(); Ui.Wait(900); Is("reset forgets the size"+tag,heldSizes(),""); mw.Hide(); }
  // where a description goes: beside the menu, never on it, above an open submenu, and always on the screen
  var scr=new System.Drawing.Rectangle(0,0,1920,1032); var mnu=new System.Drawing.Rectangle(20,700,200,120); var none0=System.Drawing.Rectangle.Empty;
  Is("tip: right of the menu",MenuTips.Place(mnu,730,none0,sz(300,40),scr,6),new System.Drawing.Point(226,730)); Is("tip: left if no room",MenuTips.Place(new System.Drawing.Rectangle(1700,700,200,120),730,none0,sz(300,40),scr,6),new System.Drawing.Point(1394,730));
  Is("tip: above the submenu",MenuTips.Place(mnu,760,new System.Drawing.Rectangle(220,760,270,130),sz(300,24),scr,6),new System.Drawing.Point(220,730)); Is("tip: stays on the screen",MenuTips.Place(mnu,1020,none0,sz(300,40),scr,6),new System.Drawing.Point(226,992));
  // 3. moving between monitors gives exactly the layout of a window made there, and moving back gives the old one
  var demo=new DemoHardware(); demo.Open(true); var shot=demo.Read(); for(int i=0;i<shot.Fans.Count;i++){ var q=FanSettings.Default(shot.Fans[i].Id,shot.Fans[i].Kind); q.Mode=i%2==0?FanMode.Curve:FanMode.Fixed; shot.Fans[i].Settings=q; } shot.AntiCheat=true; shot.DriverInstalled=shot.DriverLoaded=true; shot.Warnings.Add("A warning, so its line is there too"); var big=new System.Drawing.Rectangle(0,0,2400,1300);
  Func<float,MainWindow> make=s=>{Look.Scale=s; var u=new MainWindow(new Engine(new DemoHardware(),new Settings(),Tmp("pm-u.json"),Tmp("pm-u.txt"),null),new Settings{ShrinkToFit=false},true,false,"2.2.0"); IntPtr hnd=u.Handle; u.Bounds=big; u.Render(shot); return u;};
  foreach(int dpi in new[]{120,144,192}){ using(var here=make(1)) using(var there=make(dpi/96f)){ string before=Ui.Walk(here); Look.Scale=1; Ui.Move(here,dpi,big); Is("window to "+dpi,Ui.Diff(Ui.Walk(here),Ui.Walk(there)),"same"); Is("scale kept "+dpi,here.UiScale,dpi/96f); Ui.Move(here,96,big); Is("window back from "+dpi,Ui.Diff(Ui.Walk(here),before),"same"); } }
  var few=demo.Read(); few.Fans=shot.Fans.Take(3).ToList();
  // Windows changing its mind while the window is still rescaling: the size change inside the first one triggers the second
  foreach(int dpi in new[]{120,144,168}) using(var here=make(1)) using(var there=make(dpi/96f)){ string before=Ui.Walk(here); Look.Scale=1; int nest=0; EventHandler inside=(evA,evB)=>{ if(nest++==0) Ui.Move(here,96,big); }; var part=here.Controls[0]; part.FontChanged+=inside; Ui.Move(here,dpi,big); part.FontChanged-=inside; Is("change inside a change "+dpi,nest>0?Ui.Diff(Ui.Walk(here),before):"never nested","same"); Ui.Move(here,dpi,big); Is("and then to "+dpi,Ui.Diff(Ui.Walk(here),Ui.Walk(there)),"same"); }
  // no sideways scrollbar at any width, after growing, shrinking and moving
  foreach(int dpi in new[]{96,120,144}) using(var u=make(1)){ Look.Scale=1; u.ShowInTaskbar=false; u.Location=new System.Drawing.Point(-6000,-3000); u.Show(); u.Render(few); Ui.Move(u,dpi,new System.Drawing.Rectangle(-6000,-3000,2400,1300)); var pane=u.Controls.Cast<System.Windows.Forms.Control>().OfType<System.Windows.Forms.Panel>().First(x=>x.AutoScroll); string sideways="";
    foreach(int wide in new[]{1350,1366,1400,1700,2000}) foreach(int high in new[]{600,800,1039}) foreach(var step in new[]{new System.Drawing.Size(2600,1400),new System.Drawing.Size(wide,high)}){ u.Size=step; System.Windows.Forms.Application.DoEvents(); if(pane.HorizontalScroll.Visible) sideways+=wide+"x"+high+" "; } Is("no sideways scrollbar "+dpi,sideways,""); }
  var dlgSet=FanSettings.Default("x",FanKind.Motherboard); dlgSet.Device=Device.Aio; dlgSet.Model=CoolerModel.OtherAio; dlgSet.MinDuty=45;
  var dialogs=new Dictionary<string,Func<System.Windows.Forms.Form>>{{"setup",()=>new SetupDialog(dlgSet,"CPU Fan")},{"curve",()=>new CurveDialog(dlgSet,FanKind.Motherboard,"AIO")},{"question",()=>new ChoiceDialog("FACEIT is running. Turning the sensors on loads PawnIO, and FACEIT may block it or your game.\n\nIt's better to wait until FACEIT is closed.","Turn on anyway","Keep off")}};
  foreach(var made in dialogs) foreach(int dpi in new[]{120,144,192}){ Look.Scale=1; using(var here=made.Value()){ IntPtr hnd=here.Handle; string before=Ui.Walk(here); Look.Scale=dpi/96f; using(var there=made.Value()){ hnd=there.Handle; Look.Scale=1; Ui.Move(here,dpi,new System.Drawing.Rectangle(50,50,100,100)); Is(made.Key+" to "+dpi,Ui.Diff(Ui.Walk(here),Ui.Walk(there))+here.ClientSize,"same"+there.ClientSize); Is(made.Key+" leaves the main window's scale",Look.Scale,1f); Ui.Move(here,96,big); Is(made.Key+" back from "+dpi,Ui.Diff(Ui.Walk(here),before),"same"); } } }
  Look.Scale=1; using(var keep=new SetupDialog(dlgSet,"CPU Fan")){ Ui.Move(keep,144,big); Is("moving keeps the typed minimum",keep.Result().MinDuty,45); Is("reopened: explains the saved minimum",keep.NoteText.Contains("lower than 45%")+"|"+keep.NoteText.Contains("At 100%"),"True|False"); }
  // 4. typed into "Lowest speed", then Save without leaving the box
  foreach(var typed in new[]{"0|30","-10|30","5|30","29|30","30|30","64|64","100|100","101|100","150|100","99999999999999999999999999999999|45","abc|45","|45","4o|45","45.6|45","1e2|45"}){ var tv=typed.Split('|'); using(var dlg=new SetupDialog(dlgSet,"CPU Fan")){ dlg.TypeLowest(tv[0]); Is("typed '"+tv[0]+"'",dlg.Result().MinDuty,int.Parse(tv[1])); } }
  var fanSet=FanSettings.Default("x",FanKind.Motherboard); fanSet.Device=Device.Fan; fanSet.MinDuty=40; foreach(var typed in new[]{"0|30","-10|30","150|100","xyz|40"}){ var tv=typed.Split('|'); using(var dlg=new SetupDialog(fanSet,"CPU Fan")){ dlg.TypeLowest(tv[0]); Is("fan typed '"+tv[0]+"'",dlg.Result().MinDuty,int.Parse(tv[1])); } }
  // 5. other graphics cards, and no hub
  var TT=LibreHardwareMonitor.Hardware.SensorType.Temperature; var TL=LibreHardwareMonitor.Hardware.SensorType.Load; var TF=LibreHardwareMonitor.Hardware.SensorType.Fan;
  var NV=LibreHardwareMonitor.Hardware.HardwareType.GpuNvidia; var AM=LibreHardwareMonitor.Hardware.HardwareType.GpuAmd; var IN=LibreHardwareMonitor.Hardware.HardwareType.GpuIntel;
  var amd=GpuInfo.Card("AMD Radeon RX 7900 XTX",false,new[]{new GpuSensor(TT,"GPU Core",0,51),new GpuSensor(TT,"GPU Hot Spot",1,68),new GpuSensor(TT,"GPU Memory",2,72),new GpuSensor(TL,"GPU Core",0,40),new GpuSensor(TF,"GPU Fan",0,900)}); Is("amd full",amd.Temp+"|"+amd.Detail,"51|Hot spot 68\u00B0   Memory 72\u00B0\nLoad 40%   Fan 900 RPM");
  Is("amd without extras",GpuInfo.Card("AMD Radeon RX 580",false,new[]{new GpuSensor(TT,"GPU Core",0,51),new GpuSensor(TL,"GPU Core",0,0),new GpuSensor(TF,"GPU Fan",0,0)}).Detail,"Load 0%   Fan 0 RPM");
  foreach(float? none in new float?[]{null,0,-1,float.NaN,float.PositiveInfinity}) Is("hidden when "+none,GpuInfo.Card("Intel Arc A770",false,new[]{new GpuSensor(TT,"GPU Core",0,44),new GpuSensor(TT,"GPU Hot Spot",1,none),new GpuSensor(TT,"GPU Memory",2,none),new GpuSensor(TL,"GPU Total",0,12)}).Detail,"Load 12%");
  Is("one extra only",GpuInfo.Card("x",false,new[]{new GpuSensor(TT,"GPU Core",0,44),new GpuSensor(TT,"GPU Memory",2,60)}).Detail,"Memory 60\u00B0"); var dead=GpuInfo.Card("Intel Arc B580",false,new GpuSensor[0]); Is("card without any reading",dead.Temp+"|"+dead.Detail,"|"); Is("built-in without a reading",GpuInfo.Card("AMD Radeon(TM) Graphics",true,new GpuSensor[0]),null);
  Is("built in",string.Join(" ",new[]{"AMD Radeon(TM) Graphics","AMD Radeon 780M","AMD Radeon RX 7900 XTX","AMD Radeon RX 6800M","AMD Radeon RX Vega"}.Select(x=>GpuInfo.Integrated(AM,x,"AmdGpu"))),"True True False False False");
  Is("real card first",GpuInfo.Rank(NV,"NVIDIA GeForce RTX 3090 Ti","NvidiaGpu")<GpuInfo.Rank(AM,"AMD Radeon(TM) Graphics","AmdGpu")&&GpuInfo.Rank(IN,"Intel Arc A770","IntelDiscreteGpu")<GpuInfo.Rank(AM,"AMD Radeon(TM) Graphics","AmdGpu")&&GpuInfo.Rank(IN,"Intel UHD 770","IntelIntegratedGpu")>GpuInfo.Rank(AM,"AMD Radeon RX 580","AmdGpu"),true);
  Is("status with hub",new Snapshot{HubText="Lian Li SLInfinity",DriverText="PawnIO 2.2.0",DriverInstalled=true}.Status(),"Lian Li SLInfinity   \u00B7   PawnIO 2.2.0, unloaded"); Is("status without hub",new Snapshot{DriverText="PawnIO not installed"}.Status(),"PawnIO not installed"); Is("status, nothing",new Snapshot().Status(),"");
  Func<bool,Snapshot> hubSnap=yes=>{var q=Snap(50,50,900,900); if(!yes)q.Fans.RemoveAll(x=>x.Kind==FanKind.Hub); return q;}; Snapshot seen5=null; var nh=new Fake{Next=hubSnap(false)}; var ne=new Engine(nh,new Settings(),Tmp("pm-h.json"),Tmp("pm-h.txt"),null); ne.Updated+=x=>seen5=x;
  ne.Tick(t0); Is("never had a hub: quiet",seen5.Warnings.Count,0); nh.Next=hubSnap(true); ne.Tick(t0); nh.Next=hubSnap(false); ne.Tick(t0); Is("lost hub: said",seen5.Warnings.Any(x=>x.Contains("hub")),true);
  // 6. missing and damaged settings
  string bf=Tmp("pm-settings.json"),kept=Tmp("pm-settings.broken.json"),bk=Tmp("pm-settings.backup.json"); foreach(var x in new[]{bf,kept,bk}) System.IO.File.Delete(x);
  var fs=Settings.Load(bf); Is("missing file: made, quiet",System.IO.File.Exists(bf)+"|"+fs.Fans.Count+"|"+fs.UseDriver+"|"+(fs.Notice==null),"True|0|False|True");
  foreach(string junk in new[]{"{oops","","   ","null","[]","42","\"text\"","\0\0\0\0","{\"Fans\":5}","{\"Fans\":[{\"Id\":\"mbX\",\"Fixed\":\"loud\"}]}","{\"UseDriver\":true,\"Fans\":[{\"Id\":\"mbX\",\"Mode\":2"}){ System.IO.File.Delete(kept); System.IO.File.Delete(bk); System.IO.File.WriteAllText(bf,junk); fs=Settings.Load(bf); string label="damaged "+junk.Replace("\0","0"); Is(label,fs.Fans.Count+"|"+fs.UseDriver+"|"+(fs.Notice!=null)+"|"+(System.IO.File.Exists(kept)&&System.IO.File.ReadAllText(kept)==junk),"0|False|True|True"); fs=Settings.Load(bf); Is(label+", next start",fs.Notice,null); }
  fs=new Settings(); fs.Notice="n"; var dk=new Fake{Next=Snap(95,60,1500,900)}; var dmgE=new Engine(dk,fs,Tmp("pm-d.json"),Tmp("pm-d.txt"),null); dmgE.Updated+=x=>seen5=x; for(int i=0;i<5;i++)dmgE.Tick(t0); Is("defaults leave every fan alone",dk.Calls.Count+"|"+seen5.Fans.All(x=>x.Settings.Mode==FanMode.Untouched)+"|"+seen5.Warnings.Contains("n"),"0|True|True");
  using(new System.IO.FileStream(bf,System.IO.FileMode.Open,System.IO.FileAccess.ReadWrite,System.IO.FileShare.None)) fs=Settings.Load(bf); string wasText=System.IO.File.ReadAllText(bf); fs.ShowEmpty=true; fs.Save(bf); Is("locked file is not overwritten",(fs.Notice!=null)+"|"+(System.IO.File.ReadAllText(bf)==wasText),"True|True");
  fs=Settings.Parse("{\"Fans\":[null,{\"Id\":\"\"},{\"Id\":\"mbX\",\"Mode\":2,\"Fixed\":44},{\"Id\":\"mbX\",\"Mode\":99,\"Source\":7,\"Device\":-3,\"Fixed\":900,\"MinDuty\":-4,\"Points\":[null,{\"T\":50,\"D\":60},{\"T\":70,\"D\":20}]},{\"Id\":\"hub0/1\",\"Mode\":1,\"Points\":null}]}"); var fr=fs.Fans[0];
  Is("odd values repaired",fs.Fans.Count+"|"+fr.Mode+"|"+fr.Source+"|"+fr.Device+"|"+fr.Fixed+"|"+fr.MinDuty+"|"+string.Join(",",fr.Points.Select(x=>x.T+":"+x.D)),"2|Untouched|Cpu|NotSet|100|0|50:60,70:60"); Is("good fan next to it kept",fs.Fans[1].Mode+"|"+fs.Fans[1].Points.Count,"Auto|4");
  fs.Window=new WindowPlace{X=-5,Y=6,Width=700,Height=500,Dpi=120,Maximized=true}; fs.Save(bf); Is("window place saved",Settings.Load(bf).Window.Same(fs.Window),true); Is("notice not in the file",System.IO.File.ReadAllText(bf).Contains("Notice"),false);
  // 7. the backup, export and import
  Func<string,string> rd=System.IO.File.ReadAllText; Action<string,string> wr=System.IO.File.WriteAllText; foreach(var x in new[]{bf,kept,bk}) System.IO.File.Delete(x);
  var mine=new Settings{MinimizeToTray=true}; var myAio=FanSettings.Default("mb/0",FanKind.Motherboard); myAio.Label="AIO"; myAio.Device=Device.Aio; myAio.Model="Arctic Liquid Freezer III Pro 240 / 360"; myAio.Mode=FanMode.Fixed; myAio.Fixed=55; mine.Fans.Add(myAio);
  Is("saved",mine.Save(bf)+"|"+(rd(bk)==rd(bf)),"True|True"); string good=rd(bk);
  foreach(string junk in new[]{"","{oops","\0\0\0"}){ wr(bf,junk); fs=Settings.Load(bf); Is("backup restores "+junk.Length,fs.Fans.Count+"|"+fs.Fans[0].Fixed+"|"+fs.MinimizeToTray+"|"+fs.Notice.Contains("restored its backup")+"|"+(rd(bf)==good)+"|"+(rd(bk)==good)+"|"+(rd(kept)==junk),"1|55|True|True|True|True|True"); Is("backup, next start",Settings.Load(bf).Notice,null); }
  System.IO.File.Delete(bf); fs=Settings.Load(bf); Is("backup restores a missing file",fs.Fans.Count+"|"+fs.Notice.Contains("missing")+"|"+(rd(bf)==good),"1|True|True");
  wr(bf,"{oops"); wr(bk,"also bad"); fs=Settings.Load(bf); Is("both damaged: defaults",fs.Fans.Count+"|"+fs.UseDriver+"|"+fs.Notice.Contains("no usable backup")+"|"+(rd(bk)==rd(bf)),"0|False|True|True");
  System.IO.File.Delete(bf); wr(bk,"bad"); fs=Settings.Load(bf); Is("missing with a bad backup: said",fs.Fans.Count+"|"+(fs.Notice!=null),"0|True");
  wr(bf,good); System.IO.File.Delete(bk); Settings.Load(bf); Is("first start makes the backup",rd(bk)==good,true);
  using(new System.IO.FileStream(bf,System.IO.FileMode.Open,System.IO.FileAccess.ReadWrite,System.IO.FileShare.None)){ fs=Settings.Load(bf); fs.Fans.Clear(); Is("locked: uses the backup, saves nothing",fs.Notice.Contains("the backup")+"|"+fs.Save(bf)+"|"+(rd(bk)==good),"True|False|True"); }
  wr(bf,"{oops"); using(new System.IO.FileStream(bk,System.IO.FileMode.Open,System.IO.FileAccess.ReadWrite,System.IO.FileShare.None)) fs=Settings.Load(bf); fs.Save(bf); Is("a locked backup is not replaced",rd(bk)==good,true);
  using(new System.IO.FileStream(bf,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read)) Is("failed save leaves the backup",new Settings().Save(bf)+"|"+(rd(bk)==good),"False|True");
  string ex=Tmp("pm-export.json"); mine.UseDriver=true; mine.Window=new WindowPlace{X=1,Y=2,Width=900,Height=600,Dpi=96}; mine.Export(ex); Is("export leaves out the window",Settings.Parse(rd(ex)).Window==null&&mine.Window!=null,true);
  var none7=new HashSet<string>(); var seen7=new HashSet<string>{"mb/0","hub0/1"}; var plain7=new Settings{Window=mine.Window}; var ip=plain7.PlanImport(rd(ex),seen7); Is("import into defaults",ip.Result.Fans.Count+"|"+ip.Result.Fans[0].Fixed+"|"+ip.Result.MinimizeToTray+"|"+ip.Skipped+"|"+ip.Coolers.Count,"1|55|True|0|0"); Is("import: sensors and window stay",ip.Result.UseDriver+"|"+(ip.Result.Window==plain7.Window)+"|"+plain7.Fans.Count,"False|True|0");
  ip=plain7.PlanImport(rd(ex),none7); Is("import: unknown fan left out",ip.Result.Fans.Count+"|"+ip.Skipped+"|"+ip.Question(false).Contains("turn the sensors on")+"|"+ip.Question(true).Contains("turn the sensors on"),"0|1|True|False"); Is("import: set up here, sensors off",mine.PlanImport(rd(ex),none7).Result.Fans.Count,1);
  var other=new Settings(); var strict=myAio.Copy(); strict.Model="DeepCool LS720"; other.Fans.Add(strict); ip=other.PlanImport(rd(ex),seen7); Is("import: other cooler is pointed out",string.Join(",",ip.Coolers)+"|"+ip.Question(true).Contains("Careful"),"AIO|True");
  ip=mine.PlanImport("{\"Fans\":[]}",seen7); Is("import: fan not in the file is left alone",ip.Result.Fans[0].Mode+"|"+ip.Result.Fans[0].Device+"|"+mine.Fans[0].Mode,"Untouched|Aio|Fixed");
  ip=plain7.PlanImport("{\"Fans\":[{\"Id\":\"mb/0\",\"Mode\":2,\"Fixed\":-50,\"MinDuty\":3}]}",seen7); Is("import: floor stays",FanLogic.Floor(ip.Result.Fans[0],FanKind.Motherboard)+"|"+FanLogic.Decide(ip.Result.Fans[0],FanKind.Motherboard,new FanState(),50,50,false,t0),"30|30");
  foreach(string junk in new[]{"","{}","[]","5","{\"Fans\":3}","{\"name\":\"x\"}","{oops"}){ bool refused=false; try{plain7.PlanImport(junk,seen7);}catch(Exception){refused=true;} Is("import refuses "+junk,refused,true); }
  var ih=new Fake{Next=Snap(50,50,900,900)}; var is7=new Settings(); var ie=new Engine(ih,is7,Tmp("pm-i.json"),Tmp("pm-i.txt"),null); ie.Tick(t0); string realId=ih.Next.Fans.First(x=>x.Kind==FanKind.Motherboard).Id; string note7="";
  wr(ex,"{\"Fans\":[{\"Id\":\""+realId+"\",\"Mode\":2,\"Fixed\":60}]}"); ie.PlanImport(ex,x=>ie.UseImport(x,ok=>note7="saved "+ok)); Is("asking changes nothing",ih.Calls.Count,0); ie.Pump(); ie.Tick(t0); Is("engine import",note7+"|"+is7.Fans.Count+"|"+(ih.Calls.Count>0),"saved True|1|True");
  ih.Calls.Clear(); wr(ex,"{\"Fans\":[]}"); ie.PlanImport(ex,x=>ie.UseImport(x,ok=>{})); ie.Pump(); ie.Tick(t0); Is("import hands a fan back",ih.Calls.Count+"|"+is7.Fans[0].Mode,"1|Untouched"); ie.PlanImport(ex+".gone",x=>note7=x.Problem); ie.Pump(); Is("import: no such file",string.IsNullOrEmpty(note7),false);
  Console.WriteLine((n-bad)+"/"+n+" passed"); return bad; } }
