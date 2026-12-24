using System;using System.Linq;using Hayen;
static class AsusTests{
 public static readonly Device[] Devices=AsusModels.Known.Keys.Select(k=>new SimAsus(k).Device).ToArray();
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  var s=new SimAsus(0x1B63);var c=MakerTests.Make(s);Ok("Asus Harpe Ace Mini: read, confirmed model",c.Info.Name=="ROG Harpe Ace Mini"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Lods==null&&c.Info.Toggles.Length==0&&c.Info.Max==42000&&c.MsTrusted);
  Ok("Asus: request bytes, reading only",s.Log[0]=="12-00-00-00-00-00-00-00-00"&&s.Log.Contains("12-04-00-00-00-00-00-00-00")&&s.Log.Contains("12-04-02-00-00-00-00-00-00")&&s.Log.All(l=>l.StartsWith("12-")));
  s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=500;return p;});Ok("Asus: written, exact bytes",!c.Bad&&s.X[1]==1600&&s.Rate==2&&s.Saved>0&&s.Log.Contains("51-31-01-00-1F-00-0B-15-1F")&&s.Log.Contains("51-31-04-00-02-00-00-00-00")&&s.Log.Contains("50-03-00-00-00-00-00-00-00")); // 1600/50-1=1F, colour of stage 1
  Ok("Asus: neighbours kept",s.X[0]==400&&s.X[2]==1600&&s.X[3]==3200&&s.Colours[1].SequenceEqual(new byte[]{11,21,31})&&s.Debounce==3&&s.Snap==1);
  foreach(int v in new[]{50,42000}){int t=v;MakerTests.Put(c,p=>{p.DPI=t;return p;});Ok("Asus: "+v+" DPI",!c.Bad&&s.X[1]==v&&c.Base.DPI==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Asus: ignored change reported",c.Bad&&s.X[1]==42000);
  s=new SimAsus(0x1845);c=MakerTests.Make(s);Ok("Asus Gladius II: read, asks first",c.Info.Name=="ROG Gladius II"&&c.Base.DPI==800&&c.Base.Polling==1000&&!c.MsTrusted);MakerTests.Put(c,p=>{p.DPI=12000;p.Polling=125;return p;});Ok("Asus Gladius II: written",!c.Bad&&s.X[1]==12000&&s.X[0]==400&&s.Rate==0&&s.Debounce==3&&s.Log.Contains("51-31-01-00-77-00-00-00-00")&&s.Log.Contains("51-31-02-00-00-00-00-00-00"));
  foreach(int pid in AsusModels.Known.Keys){bool has=new[]{0x1A92,0x1A94,0x1A70,0x1A72,0x1B63}.Contains(pid);s=new SimAsus(pid);c=MakerTests.Make(s);Ok("Asus "+pid.ToString("x")+(has?": battery, request bytes":": no battery, not asked"),has?Cell(c,82,false)&&s.Log.Contains("12-07-00-00-00-00-00-00-00"):Bare(c)&&!s.Log.Any(l=>l.StartsWith("12-07")));}
  s=new SimAsus(0x1A94){Plug=1};Ok("Asus: battery charging",Cell(MakerTests.Make(s),82,true));s.Plug=2;Ok("Asus: battery, unknown state",Cell(MakerTests.Make(s),82,null));foreach(int v in new[]{0,101}){s.Cell=(byte)v;Ok("Asus: battery "+v+" is not shown, the rest is",Bare(MakerTests.Make(s)));}
  s=new SimAsus(0x1A94){On=false};c=MakerTests.Make(s);Ok("Asus receiver: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;s.Naps=1;c.Poll().Wait();Ok("Asus receiver: wakes, first refusal repeated",c.Ms!=null&&c.Base.DPI==800);
  s.Y[1]=400;c=MakerTests.Make(s);MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("Asus: different X and Y left alone",c.Bad&&s.X[1]==800&&s.Y[1]==400);
  s=new SimAsus(0x1A88){Junk=true};c=MakerTests.Make(s);Ok("Asus: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
 }
}
