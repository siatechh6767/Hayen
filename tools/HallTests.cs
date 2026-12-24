// Magnetic keyboards of the makers added through Hall, against simulated devices.
using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Threading.Tasks;using Hayen;
static class HallTests{
 static int n;static string root;
 public static Core Make(IFake f){var k=new Core(new SimBus{Keyboard=false,Mouse=false,Fake=f},Path.Combine(root,"hl"+System.Threading.Interlocked.Increment(ref n)));k.Catalog.Online=()=>false;k.Ask=(h,t,o)=>Task.FromResult(true);k.Scan().Wait();return k;}
 /// The id of the key with this label, as Marked and Pair use it.
 public static int Key(Core k,string label){return Magnet.Id(k.Def.Keys.First(x=>x.Label==label));}
 public static Tune At(Core k,string label){return k.MagBase.Tunes[k.MagBase.Find(Key(k,label))];}
 /// Changes keys the way the app does: allow if needed, mark, edit, apply.
 public static void Put(Core k,string[] labels,Func<Tune,Tune> f){if(!k.Trusted)k.Trust().Wait();k.MarkAll(labels.Select(l=>Key(k,l)));k.EditTune(f);k.ApplySwitches().Wait();}
 public static void Pair(Core k,string a,string b,int mode){if(!k.Trusted)k.Trust().Wait();k.AddPair(Key(k,a),Key(k,b),mode);k.ApplySwitches().Wait();}
 public static void Light(Core k,Func<Light,Light> f){if(!k.Trusted)k.Trust().Wait();k.EditLight(f);k.ApplyLight().Wait();}
 public static void Run(Action<string,bool> Ok,string dir){
  root=dir;
  // runs every SomethingHallTests class in tools\halls: Run(Ok), and Devices, one example of each interface it drives
  foreach(var t in typeof(HallTests).Assembly.GetTypes().Where(t=>t.Name.EndsWith("HallTests")&&t.GetField("Devices")!=null).OrderBy(t=>t.Name)){t.GetMethod("Run").Invoke(null,new object[]{Ok});foreach(var d in (Device[])t.GetField("Devices").GetValue(null))Ok(t.Name+string.Format(": {0:X4}:{1:X4} {2:X4}:{3:X4} has one driver",d.Vendor,d.Product,d.Page,d.Usage),Hall.All.Count(m=>m.Owns(d))==1&&!d.AnyMouse&&!d.IsFgg&&!d.IsDeer);}
 }
}
