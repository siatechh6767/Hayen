// Mice of the makers added through Maker, against simulated devices.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading.Tasks;using Hayen;
static class MakerTests{
 static int n;static string root;
 public static Core Make(IFake f){var k=new Core(new SimBus{Keyboard=false,Mouse=false,Fake=f},Path.Combine(root,"mk"+System.Threading.Interlocked.Increment(ref n)));k.Catalog.Online=()=>false;k.Ask=(h,t,o)=>Task.FromResult(true);k.Scan().Wait();return k;}
 /// Changes a value the way the app does: allow if needed, edit, apply.
 public static void Put(Core k,Func<MouseProfile,MouseProfile> f){if(!k.MsTrusted)k.TrustMouse().Wait();k.Edit(f(k.Draft));k.ApplyMouse().Wait();}
 public static void Run(Action<string,bool> Ok,string dir){root=dir;Pulsar(Ok);Each(Ok,dir);}
 /// Runs every SomethingTests class in tools\makers: Run(Ok), and Devices, one example of each interface it drives.
 public static void Each(Action<string,bool> Ok,string dir){root=dir;foreach(var t in typeof(MakerTests).Assembly.GetTypes().Where(t=>t.Name.EndsWith("Tests")&&!t.Name.EndsWith("HallTests")&&t.GetField("Devices")!=null).OrderBy(t=>t.Name)){t.GetMethod("Run").Invoke(null,new object[]{Ok});foreach(var d in (Device[])t.GetField("Devices").GetValue(null))Ok(t.Name+string.Format(": {0:X4}:{1:X4} {2:X4}:{3:X4} has one driver",d.Vendor,d.Product,d.Page,d.Usage),Maker.All.Count(m=>m.Owns(d))+(d.IsAtk?1:0)+(d.IsRazer?1:0)+(d.IsLogi?1:0)+(d.IsMouse?1:0)+(d.IsShark?1:0)==1);}}

 static void Pulsar(Action<string,bool> Ok){
  var a=new SimAtk.State{Vendor=0x3710,Pid=0x5400,Cid=0x57,Mid=1,Type=3,Mute=true};Func<SimAtk.State,Core> make=s=>{var k=new Core(new SimBus{Keyboard=false,Mouse=false,Atk=s},Path.Combine(root,"pl"+n++));k.Catalog.Online=()=>false;k.Ask=(h,t,o)=>Task.FromResult(true);k.Scan().Wait();return k;};
  var c=make(a);Ok("Pulsar CrazyLight: named, read, asks first",c.Info.Name=="Pulsar X2 CrazyLight Mini"&&c.Base.DPI==160&&c.Info.Max==32000&&c.Info.Rates.Last()==8000&&!c.MsTrusted);Ok("Pulsar: control handed back after reading",!a.Held&&a.Log.Any(x=>x.StartsWith("08-03-00-00-00-00-01"))&&a.Log.All(x=>x.Substring(3,2)!="07"));
  Put(c,p=>{p.DPI=31000;p.Polling=4000;p.LOD=0;p.Hyper=true;return p;});Ok("Pulsar CrazyLight: written and read back",!c.Bad&&c.Base.DPI==31000&&a.Live[0][0]==0x20&&a.Live[0][10]==3&&a.Live[0][0xB1]==1&&!a.Held&&!a.Log.Any(x=>x.Substring(3,2)=="0F"));
  a.Offline=true;c.Scan().Wait();Ok("Pulsar: mouse off behind its receiver",c.Ms==null&&c.Items[0].Asleep&&!a.Held);a.Offline=false;c.Poll().Wait();Ok("Pulsar: wakes up",c.Ms!=null);
  a=new SimAtk.State{Vendor=0x3554,Pid=0xF508,Cid=6,Mid=0x0A,Type=1,Mute=true,NoBank=true};c=make(a);Ok("Pulsar X2V2: older kind without profiles, 4K",c.Info.Name=="Pulsar X2V2 Wireless"&&c.Base.DPI==800&&c.Info.Max==26000&&c.Info.Lods.Length==2&&c.Info.Rates.Last()==4000);Put(c,p=>{p.DPI=1600;return p;});Ok("Pulsar X2V2: DPI",!c.Bad&&a.Live[0][16]==31);
  a=new SimAtk.State{Vendor=0x3554,Pid=0xF508,Cid=9,Mid=1,Type=0,Mute=true};c=make(a);Ok("Pulsar: another maker behind the shared number is left alone",c.Ms==null&&!c.Items[0].Ready&&!a.Held);a=new SimAtk.State{Vendor=0x3710,Pid=0x5400,Cid=0x57,Mid=0x6C,Type=0,Mute=true};c=make(a);Ok("Pulsar: unknown model gets a link",c.Ms==null&&c.Items[0].Url.Contains("pulsar"));
  a=new SimAtk.State{Vendor=0x3710,Pid=0x5400,Cid=0x57,Mid=1,Type=3,Mute=true};c=make(a);c.TrustMouse().Wait();a.Mid=2;a.Log.Clear();Put(c,p=>{p.DPI=400;return p;});Ok("Pulsar: mouse swapped meanwhile, nothing written",c.Bad&&a.Log.All(x=>x.Substring(3,2)!="07"));

  Ok("Pulsar: "+PulsarMakers.Count+" models named",PulsarMakers.Count>130);
 }
}
