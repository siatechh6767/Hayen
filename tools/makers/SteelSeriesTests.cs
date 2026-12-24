using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading.Tasks;using Hayen;
static class SteelSeriesTests{
 public static readonly Device[] Devices={new SimSteelSeries().Device,new SimSteelSeries{Pid=0x1838}.Device,new SimSteelSeries{Pid=0x182C}.Device,new SimSteelSeries{Pid=0x1870}.Device};
 static string Pad(string s){while(s.Length<47)s+="-00";return s;}
 /// Product, DPI, rate, then every message expected on Apply, worked out by hand from the documented layouts.
 static readonly string[] Bytes={
  "1702 4000 1000 10-00,16-00,03-01-01,04-00-01,09-00","1729 3200 500 10-00,16-00,03-01-49,04-00-02,09-00","1710 6500 125 10-00,16-00,03-01-82,04-00-04,09-00","1369 5670 250 10-00,16-00,03-01-3F,04-00-03,09-00",
  "1720 12000 500 90-00,53-00-01-77-00-42,54-00-02,59-00","1722 100 1000 90-00,53-00-01-00-00-42,54-00-01,59-00","1724 1600 125 10-00,03-00-01-0F-00-42,04-00-04,09-00","172B 1600 500 AA-01,15-01-0F,17-02,09","1726 800 250 AA-01,15-01-07,17-03,09",
  "1832 18000 500 90-00,55-00-01-01-68-01,54-00-02,59-00","1824 3200 125 10-00,0B-00-01-01-4A,04-00-04,09-00","1870 3200 500 90,34-01-00-49-49-49-49-49-49-49-49-49-49,2B-02,11","1830 18000 125 AA-01,20-01-01-D6-00,17-03,09","1872 1600 500 AA-01,2C-01-01-12-12-12-12-12-12-12-12-12-12,17-01,09",
  "183C 1600 500 90,2D-01-00-12-12-12-12-12,2B-02,11","184D 18000 125 90-00,2D-01-00-68-01-68-01-68-01-68-01-68-01,2B-04,11","1836 1600 500 2D-01-01-24,2B-02,11-00","1850 1600 500 2D-01-00-12,2B-02,11-00","182C 16000 250 61-01-00-40-01,5D-03,59",
  "183A 400 500 92,2D-01-00-04,2B-01,11-00","1838 400 500 D2,6D-01-00-04,6B-01,51-00","1854 18000 125 92,2D-01-00-D6,2B-03,11-00","1858 1600 250 D2,6D-01-00-12,6B-02,51-00","1840 100 500 D2,6D-01-00-00,6B-01,51-00"};
 public static void Run(Action<string,bool> Ok){
  int good=0;var wrong="";foreach(var id in SteelSeries.Models.Keys){var s=new SimSteelSeries{Pid=id};var k=MakerTests.Make(s);bool asked=s.Log.Count<=2&&s.Log.All(l=>new[]{"10-00","90-00","92-00","D2-00","AA-01"}.Contains(l.Substring(0,5))&&l.Substring(5).Replace("-00","")=="");if(k.Ms!=null&&k.Info.Name.StartsWith("SteelSeries ")&&!k.Info.Readable&&!k.MsTrusted&&asked&&Maker.Of(s.Device).Air(s.Device)==SteelSeries.Models[id].Air)good++;else wrong+=" "+id.ToString("x");}
  Ok("SteelSeries: all 66 models connect, asked at most for version or battery"+wrong,good==66&&SteelSeries.Models.Count==66);
  foreach(var row in Bytes){var p=row.Split(' ');var s=new SimSteelSeries{Pid=Convert.ToInt32(p[0],16)};var k=MakerTests.Make(s);k.TrustMouse().Wait();s.Log.Clear();int dpi=int.Parse(p[1]),hz=int.Parse(p[2]);k.Edit(new MouseProfile{DPI=dpi,Polling=hz,LOD=k.Draft.LOD,Motion=k.Draft.Motion,Hyper=k.Draft.Hyper,Snap=k.Draft.Snap});k.ApplyMouse().Wait();
   var want=p[3].Split(',').Select(Pad).ToList();var got=s.Log.ToList();while(got.Count>1&&got[1]==got[0])got.RemoveAt(0);Ok("SteelSeries "+p[0]+": exact bytes, nothing else sent",!k.Bad&&got.SequenceEqual(want));}
  // the app around a mouse that cannot be read
  var a=new SimSteelSeries{Pid=0x1710,Stage=2};var bus=new SimBus{Keyboard=false,Mouse=false,Fake=a};var dir=Path.Combine(Path.GetTempPath(),"Hayen-ss-"+Guid.NewGuid().ToString("N"));
  Func<Core> open=()=>{var k=new Core(bus,dir);k.Catalog.Online=()=>false;k.Ask=(h,t,o)=>Task.FromResult(true);k.Scan().Wait();return k;};
  try{
   var c=open();Ok("SteelSeries: says it cannot be read",c.MsStatus.ToString()==((Msg)"연결됨 · 현재 값을 읽을 수 없는 모델").ToString()&&c.Items[0].Status.ToString()==c.MsStatus.ToString()&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Lods==null&&c.Info.Toggles.Length==0);
   c.Edit(new MouseProfile{DPI=1600,Polling=500});a.Log.Clear();c.ApplyMouse().Wait();Ok("SteelSeries: nothing sent before the owner allows it",a.Log.Count==0);
   MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=500;return p;});Ok("SteelSeries: stage in use changed, the other left alone",!c.Bad&&a.Log.Contains(Pad("03-02-20"))&&!a.Log.Any(l=>l.StartsWith("03-01")));
   var last=((Msg)"연결됨 · 마지막으로 보낸 값 표시").ToString();Ok("SteelSeries: status after sending",c.MsStatus.ToString()==last&&c.Base.DPI==1600&&!c.Dirty);
   a.Log.Clear();c.Scan().Wait();Ok("SteelSeries: last sent values after a rescan",c.Base.DPI==1600&&c.Base.Polling==500&&c.MsStatus.ToString()==last&&a.Log.All(l=>l==Pad("10-00")));
   c=open();Ok("SteelSeries: last sent values after a restart",c.Base.DPI==1600&&c.Base.Polling==500&&c.MsStatus.ToString()==last&&c.MsTrusted);
   a.Stage=3;a.Log.Clear();c.Edit(new MouseProfile{DPI=400,Polling=500});c.ApplyMouse().Wait();Ok("SteelSeries: unknown stage, nothing changed or remembered",c.Bad&&a.Log.All(l=>l==Pad("10-00")||l==Pad("16-00")));c=open();Ok("SteelSeries: a failed send is not remembered",c.Base.DPI==1600);
  }finally{Directory.Delete(dir,true);}
  var r=new SimSteelSeries{Pid=0x1838,On=false};var e=MakerTests.Make(r);Ok("SteelSeries receiver: asleep",e.Ms==null&&e.Items[0].Asleep);r.On=true;e.Poll().Wait();Ok("SteelSeries receiver: wakes up",e.Ms!=null);
  foreach(int id in new[]{0x1870,0x1830}){r=new SimSteelSeries{Pid=id,Nonsense=true};e=MakerTests.Make(r);Ok("SteelSeries "+id.ToString("x")+": an answer that makes no sense is not accepted",e.Ms==null);}
  Func<int,int,int,Power> steps=(id,v,x)=>{var k=MakerTests.Make(new SimSteelSeries{Pid=id,Steps=v});return k.Ms==null?new Power():k.MsPower;},plain=(id,v,on)=>{var k=MakerTests.Make(new SimSteelSeries{Pid=id,Cell=v,Plug=on});return k.Ms==null?new Power():k.MsPower;};
  Ok("SteelSeries Aerox and Prime wireless: battery",new[]{0x183A,0x1838,0x1878,0x1852,0x1858,0x1848,0x1840}.All(id=>Power.Of(45,false).Same(steps(id,0x0A,0))&&Power.Of(100,false).Same(steps(id,0x15,0))&&Power.Of(5,true).Same(steps(id,0x82,0))&&Power.Of(100,true).Same(steps(id,0xFF,0))));Ok("SteelSeries wireless: battery nonsense not shown",new[]{0,1,0x16,0x7E}.All(v=>steps(0x1838,v,0)==null));
  Ok("SteelSeries Rival 650 and Rival 3 Wireless: battery",new[]{0x172B,0x1726,0x1830}.All(id=>Power.Of(80,false).Same(plain(id,80,0))&&Power.Of(100,true).Same(plain(id,100,1))&&Power.Of(9).Same(plain(id,9,5))&&plain(id,0,0)==null));Ok("SteelSeries: a receiver's notice or a longer answer is no level",plain(0x1726,0x40,0)==null&&MakerTests.Make(new SimSteelSeries{Pid=0x1830,Tail=3}).MsPower==null);
  r=new SimSteelSeries{Pid=0x1838};e=MakerTests.Make(r);Ok("SteelSeries: battery taken from the greeting, nothing more asked",e.MsPower!=null&&r.Log.All(l=>l==Pad("D2")));Ok("SteelSeries: no battery on the cable models and Rival 3 Wireless Gen 2",new[]{0x1710,0x1824,0x1836,0x182C,0x1832,0x1872}.All(id=>{var k=MakerTests.Make(new SimSteelSeries{Pid=id});return k.Ms!=null&&k.MsPower==null;}));
  Func<int,string,bool> own=(id,mi)=>Maker.Of(new SimSteelSeries{Pid=id,Mi=mi}.Device)!=null;Ok("SteelSeries: only the settings interface",own(0x1824,"&mi_03&")&&!own(0x1824,"&mi_00&")&&own(0x1710,"&mi_00&")&&!own(0x1710,"&mi_01&"));
  Ok("SteelSeries: left out models and other products",!own(0x1890,"")&&!own(0x1892,"")&&!own(0x1880,"")&&!own(0x1882,"")&&!own(0x1610,""));
  var d=new SimSteelSeries{Pid=0x182C}.Device;d.Page=0xFF00;Ok("SteelSeries: a model that cannot be asked needs page FFC0",Maker.Of(d)==null);
  foreach(int id in new[]{0x1702,0x1369,0x1824,0x1830,0x182C}){r=new SimSteelSeries{Pid=id};e=MakerTests.Make(r);int lo=e.Info.Min,hi=e.Info.Max;MakerTests.Put(e,p=>{p.DPI=lo;return p;});bool ok=!e.Bad;MakerTests.Put(e,p=>{p.DPI=hi;return p;});Ok("SteelSeries "+id.ToString("x")+": lowest and highest DPI",ok&&!e.Bad&&e.Base.DPI==hi&&lo<hi);}
 }
}
