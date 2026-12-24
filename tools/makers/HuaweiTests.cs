using System;using System.Linq;using Hayen;
static class HuaweiTests{
 public static readonly Device[] Devices={new SimHuawei().Device,new SimHuawei{Pid=0x10B0}.Device,new SimHuawei{Pid=0x10B1}.Device};
 public static void Run(Action<string,bool> Ok){
  foreach(int pid in new[]{0x10A8,0x10B0}){var h=pid.ToString("X");var s=new SimHuawei{Pid=pid};var c=MakerTests.Make(s);Ok("HUAWEI "+h+": read",c.Info.Name=="HUAWEI Wireless Mouse GT"&&c.Base.DPI==1600&&c.Base.Polling==1000&&c.Info.Max==16000&&!c.MsTrusted);Ok("HUAWEI "+h+": only questions on connect",s.Log.All(l=>l=="00-C0-00-04-00-27-34-42-51-00-00-00-00"||l=="00-C0-0A-00-00-00-00-00-00-00-00-00-00"));
   MakerTests.Put(c,p=>{p.DPI=3000;p.Polling=125;return p;});Ok("HUAWEI "+h+": written and stored, other stages kept",!c.Bad&&s.Stored&&s.Stages.SequenceEqual(new byte[]{4,8,30,32,76})&&s.Active==2&&s.Rate==3&&s.Log.Contains("00-40-06-07-00-02-01-04-08-1E-20-4C-00")&&s.Log.Contains("00-40-04-01-00-03-00-00-00-00-00-00-00")&&s.Log.Contains("00-40-60-07-00-"+h.Substring(2)+"-10-01-00-00-00-00-00"));
   foreach(int v in new[]{100,16000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("HUAWEI "+h+": "+v+" DPI",!c.Bad&&c.Base.DPI==v&&s.Stages[2]==v/100);}
   s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("HUAWEI "+h+": ignored change reported",c.Bad&&c.Base.DPI==16000);}
  foreach(int pid in new[]{0x10A8,0x10B0,0x10B1}){string n="HUAWEI "+pid.ToString("X")+" battery: ";var s=new SimHuawei{Pid=pid};var c=MakerTests.Make(s);Ok(n+"level, charging not told, bytes",c.MsPower!=null&&c.MsPower.Percent==82&&c.MsPower.Charging==null&&s.Log.Count(l=>l==(pid==0x10B1?"04":"00")+"-C0-0A-00-00-00-00-00-00-00-00-00-00")==1);foreach(int v in new[]{0,101}){s.Cell=v;c=MakerTests.Make(s);Ok(n+v+" is not shown, DPI is",c.MsPower==null&&c.Base.DPI==1600);}}
  var b=new SimHuawei{Pid=0x10B1,On=false};var d=MakerTests.Make(b);Ok("HUAWEI Bluetooth: asleep",d.Ms==null&&d.Items[0].Asleep);b.On=true;d.Poll().Wait();Ok("HUAWEI Bluetooth: wakes up, no polling rate",d.Ms!=null&&d.Base.DPI==1600&&d.Info.Rates.Length==0);
  MakerTests.Put(d,p=>{p.DPI=800;return p;});Ok("HUAWEI Bluetooth: DPI written on report 4",!d.Bad&&b.Stages[2]==8&&b.Stored&&b.Log.Contains("04-40-06-07-00-02-01-04-08-08-20-4C-00")&&!b.Log.Any(l=>l.StartsWith("04-40-04")));
  Ok("HUAWEI: refusal and nonsense not shown",MakerTests.Make(new SimHuawei{Refuse=true}).Ms==null&&MakerTests.Make(new SimHuawei{Active=9}).Ms==null&&MakerTests.Make(new SimHuawei{Rate=4}).Ms==null&&MakerTests.Make(new SimHuawei{Stages=new byte[5]}).Ms==null);
 }
}
