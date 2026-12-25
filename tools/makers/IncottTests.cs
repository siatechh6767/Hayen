using System;using System.Linq;using Hayen;
static class IncottTests{
 public static readonly Device[] Devices={new SimIncott().Device,new SimIncott{Pid=0x622C}.Device};
 public static void Run(Action<string,bool> Ok){
  IncottMouse.Pace=0;var x=new SimIncott();var c=MakerTests.Make(x);Ok("Incott G23V2 Pro: read",c.Info.Name=="Incott G23V2 Pro"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&!c.Base.Hyper&&c.Info.Max==45000&&c.Info.Safe);
  Ok("Incott: request bytes, reading only",x.Log[0]=="8F-00-00-00-00-00-00-00"&&x.Log.Contains("82-01-00-00-00-00-00-01")&&x.Log.Contains("82-01-00-00-00-00-00-02")&&x.Log.All(l=>l[0]=='8'));
  MakerTests.Put(c,p=>{p.DPI=25000;p.Polling=8000;p.LOD=0;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});Ok("Incott: written",!c.Bad&&c.Base.DPI==25000&&x.Rate==4&&x.Opt.SequenceEqual(new byte[]{0,2,1,1,0})&&x.Log.Contains("02-01-F3-01-00-00-00-00")&&x.Log.Contains("01-04-00-00-00-00-00-00"));
  Ok("Incott: other stages untouched",x.Xs.SequenceEqual(new[]{7,499,31,47,63,127})&&x.Ys.SequenceEqual(x.Xs)&&x.Stage==1&&x.Count==4);
  foreach(int v in new[]{50,45000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Incott: DPI "+v,!c.Bad&&c.Base.DPI==v&&x.Xs[1]==v/50-1);}foreach(int hz in new[]{125,250,500,2000,4000}){MakerTests.Put(c,p=>{p.Polling=hz;return p;});Ok("Incott: "+hz+" Hz",!c.Bad&&c.Base.Polling==hz);}Ok("Incott: 4000 Hz code",x.Rate==5);
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Incott: ignored change reported",c.Bad&&c.Base.DPI==45000);
  x=new SimIncott{Pid=0x622C,Code=3,Sensor=0};c=MakerTests.Make(x);Ok("Incott G24: cable, other sensor",c.Info.Name=="Incott G24"&&c.Info.Max==32000&&c.Info.Rates.Last()==1000&&c.Info.Lods.Length==2&&c.Base.LOD==0&&!c.Info.Safe);MakerTests.Put(c,p=>{p.LOD=1;return p;});Ok("Incott G24: height",!c.Bad&&x.Opt[1]==1);
  x=new SimIncott();x.Ys[1]=31;c=MakerTests.Make(x);MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Incott: different X and Y left alone",c.Bad&&x.Ys[1]==31&&x.Xs[1]==15);
  x=new SimIncott{On=false};c=MakerTests.Make(x);Ok("Incott: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("Incott: wakes up",c.Ms!=null);
  x=new SimIncott{Code=0x33};c=MakerTests.Make(x);Ok("Incott: unknown model not shown",c.Ms==null&&c.Items[0].Url==null);x=new SimIncott{Stage=5};c=MakerTests.Make(x);Ok("Incott: nonsense not shown",c.Ms==null&&c.Items[0].Url==null);
  foreach(int pid in new[]{0x522C,0x622C}){x=new SimIncott{Pid=pid};c=MakerTests.Make(x);string n="Incott "+pid.ToString("x4")+": ";Ok(n+"extra settings read",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"mode","debounce","sleep"})&&c.Base.Ask("mode",9)==1&&c.Base.Ask("debounce",9)==4&&c.Base.Ask("sleep",9)==300&&x.Log.Contains("84-05-00-00-00-00-00-00")&&x.Log.Contains("85-01-00-00-00-00-00-00")&&x.Log.Contains("85-03-00-00-00-00-00-00")&&x.Log.All(l=>l[0]=='8'));
   x.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;return p.With("mode",2).With("debounce",0).With("sleep",900);});Ok(n+"written together, exact bytes",!c.Bad&&x.Xs[1]==31&&x.Opt.SequenceEqual(new byte[]{0,0,0,0,1})&&x.Mode==2&&x.Bounce==0&&x.Rest==900&&x.Log.Where(l=>l[0]=='0').SequenceEqual(new[]{"02-01-1F-00-00-00-00-00","04-05-02-00-00-00-00-00","05-01-00-00-00-00-00-00","05-03-84-03-00-00-00-00"}));}
  MakerTests.Put(c,p=>p.With("mode",0).With("debounce",30).With("sleep",10));Ok("Incott: the other ends",!c.Bad&&x.Mode==0&&x.Bounce==30&&x.Rest==10);x=new SimIncott{Rest=901,Mode=3,Bounce=31};c=MakerTests.Make(x);Ok("Incott: odd values not offered",c.Ms!=null&&c.Info.Extras.Length==0);x=new SimIncott{Plain=true};c=MakerTests.Make(x);Ok("Incott: works without the extra settings",c.Ms!=null&&c.Info.Extras.Length==0&&c.Base.DPI==800);
 }
}
