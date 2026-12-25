using System;using System.Linq;using Hayen;
static class RapooTests{
 public static readonly Device[] Devices={new SimRapoo().Device,new SimRapoo{Pid=0x1422}.Device};
 public static void Run(Action<string,bool> Ok){
  var s=new SimRapoo();var c=MakerTests.Make(s);Ok("Rapoo VT2: read from the profile in use",c.Info.Name=="Rapoo VT2"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.Motion&&!c.Base.Hyper&&!c.Base.Snap&&c.Info.Lods==null&&c.Info.Toggles.Length==3&&c.Info.Max==26000&&!c.MsTrusted);
  Ok("Rapoo VT2: only reads on connect",s.Log[0]=="06-FF-A4-01-0C-01-00-00-00-00-00"&&s.Log.All(l=>l.Substring(6,2)=="A4"));
  var old=(byte[])s.Mem.Clone();MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=8000;p.Motion=false;p.Hyper=true;return p;});
  // 3200 = 0C80; profile 1 starts at 0400, stage 1 is two bytes further; F3 with ripple on becomes F1
  Ok("Rapoo VT2: exact bytes",!c.Bad&&s.Log.Contains("06-FF-A5-02-8A-0C-00-00-80-0C-00")&&s.Log.Contains("06-FF-A5-02-CA-0C-00-00-80-0C-00")&&s.Log.Contains("06-FF-A5-01-80-0C-00-00-81-00-00")&&s.Log.Contains("06-FF-A5-01-85-0C-00-00-00-00-00")&&s.Log.Contains("06-FF-A5-01-C3-0C-00-00-F1-00-00"));
  var changed=Enumerable.Range(0,old.Length).Where(i=>old[i]!=s.Mem[i]).ToArray();Ok("Rapoo VT2: nothing else in memory changed",changed.All(i=>new[]{0xC80,0xC85,0xC8A,0xC8B,0xCC3,0xCCA,0xCCB}.Contains(i))&&c.Base.Hyper&&!c.Base.Snap&&!c.Base.Motion);
  MakerTests.Put(c,p=>{p.Snap=true;return p;});Ok("Rapoo VT2: angle snap",!c.Bad&&s.Mem[0xCC3]==0xF0);foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Rapoo VT2: "+v+" DPI",!c.Bad&&c.Base.DPI==v);}
  foreach(int v in new[]{125,250,500,1000,2000,4000}){MakerTests.Put(c,p=>{p.Polling=v;return p;});Ok("Rapoo VT2: "+v+" Hz",!c.Bad&&c.Base.Polling==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Rapoo VT2: ignored change reported",c.Bad&&c.Base.DPI==26000);
  s=new SimRapoo{Pid=0x1422,On=false};c=MakerTests.Make(s);Ok("Rapoo VT2 receiver: asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;s.Lag=true;c.Poll().Wait();Ok("Rapoo VT2 receiver: wakes up, late results sorted out",c.Ms!=null&&c.Base.DPI==800&&c.Base.Polling==1000&&s.Log.Last().StartsWith("06-A5-A4"));MakerTests.Put(c,p=>{p.DPI=1200;return p;});Ok("Rapoo VT2 receiver: written",!c.Bad&&s.Mem[0xC8A]==0xB0&&s.Mem[0xC8B]==4);
  s=new SimRapoo();s.Set(0xCCA,0x40,6);c=MakerTests.Make(s);MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Rapoo VT2: different X and Y left alone",c.Bad&&s.Mem[0xC8A]==0x20&&s.Mem[0xCCA]==0x40);
  Func<int,int,bool> bad=(at,v)=>{var z=new SimRapoo();z.Set(at,v);return MakerTests.Make(z).Ms==null;};Ok("Rapoo VT2: nonsense not shown",bad(0x10C,9)&&bad(0xC80,3)&&bad(0xC98,5)&&bad(0xC96,9)&&bad(0xC8B,0xFF)&&bad(0xC85,7));
  var d=new SimRapoo{Pid=0x4405}.Device;d.Usage=0x0E;Ok("Rapoo VT9 Pro: left alone",Maker.Of(d)==null);
  s=new SimRapoo();c=MakerTests.Make(s);Ok("Rapoo VT2: extra settings read",string.Join(",",c.Info.Extras.Select(e=>e.Key))=="angle,debounce,sleep"&&c.Base.Ask("angle",9)==0&&c.Base.Ask("debounce",9)==4&&c.Base.Ask("sleep",9)==7200);old=(byte[])s.Mem.Clone();MakerTests.Put(c,p=>{p.DPI=1600;p.Hyper=true;return p.With("angle",-30).With("debounce",18).With("sleep",120);});
  Ok("Rapoo VT2: extra settings with the DPI, exact bytes",!c.Bad&&s.Log.Contains("06-FF-A5-01-C0-0C-00-00-12-00-00")&&s.Log.Contains("06-FF-A5-01-C2-0C-00-00-02-00-00")&&s.Log.Contains("06-FF-A5-01-C4-0C-00-00-E2-00-00"));Ok("Rapoo VT2: button release time and the rest kept",s.Mem[0xCC1]==4&&s.Mem[0xCC3]==0xF1&&Enumerable.Range(0,old.Length).Where(i=>old[i]!=s.Mem[i]).All(i=>new[]{0xC8A,0xC8B,0xCCA,0xCCB,0xCC0,0xCC2,0xCC3,0xCC4}.Contains(i)));
  s=new SimRapoo();s.Set(0xCC0,17,4,1,0xF3,90);c=MakerTests.Make(s);Ok("Rapoo VT2: odd extra values not offered",c.Info.Extras.Length==0&&c.Base.DPI==800);
 }
}
