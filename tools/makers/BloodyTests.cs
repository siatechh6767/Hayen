using System;using System.Linq;using Hayen;
static class BloodyTests{
 public static readonly Device[] Devices={new SimBloody().Device};
 public static void Run(Action<string,bool> Ok){
  var x=new SimBloody();var c=MakerTests.Make(x);Ok("Bloody R36 Ultra: read",c.Info.Name=="A4Tech Bloody R36 Ultra"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Rates.SequenceEqual(new[]{1000,2000})&&c.MsTrusted);
  Ok("Bloody R36 Ultra: request bytes, reading only, reports off again",x.Log[0]=="07-1F-00-00-00-00-00-00-00-00-00-00-00-00-00"&&x.Log[1]=="07-09-00-00-00-00-00-00-01-00-00-00-00-00-00"&&x.Log.All(l=>!l.StartsWith("07-0D"))&&!x.Talking);
  MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=2000;return p;});Ok("Bloody R36 Ultra: written, other stages kept",!c.Bad&&c.Base.DPI==3200&&c.Base.Polling==2000&&x.Level==2&&x.Count==4&&x.Codes.SequenceEqual(new byte[]{8,72,35,71,90})&&x.Log.Contains("07-0D-00-00-00-00-00-00-04-01-40-40-48-11-00")&&!x.Talking);
  foreach(int d in new[]{100,6000}){int v=d;MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Bloody R36 Ultra: "+d+" DPI",!c.Bad&&c.Base.DPI==d);}x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Bloody R36 Ultra: ignored change reported",c.Bad&&c.Base.DPI==6000);
  x=new SimBloody{On=false};c=MakerTests.Make(x);Ok("Bloody R36 Ultra: asleep, reports off again",c.Ms==null&&c.Items[0].Asleep&&!x.Talking);x.On=true;c.Poll().Wait();Ok("Bloody R36 Ultra: wakes up",c.Ms!=null);
  x=new SimBloody{Family=1};c=MakerTests.Make(x);Ok("Bloody: another model is left alone",c.Ms==null&&c.Items[0].Url!=null&&x.Log.All(l=>l.StartsWith("07-1F")));x=new SimBloody{Rate=0x77};c=MakerTests.Make(x);Ok("Bloody R36 Ultra: a reply that makes no sense is not shown",c.Ms==null);
  x=new SimBloody{Level=5};c=MakerTests.Make(x);x.Log.Clear();MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Bloody R36 Ultra: stage outside the list is not written",c.Bad&&x.Log.All(l=>!l.StartsWith("07-0D")));
 }
}
