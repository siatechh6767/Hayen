using System;using System.Linq;using Hayen;
static class GloriousTests{
 public static readonly Device[] Devices={new SimGlorious().Device,SimGlorious.First(0x36).Device,SimGlorious.First(0x33).Device,SimGlorious.First(0xA000).Device};
 public static void Run(Action<string,bool> Ok){int pace=MouseSession.Pace;MouseSession.Pace=0;try{
  var s=new SimGlorious();var c=MakerTests.Make(s);Ok("Glorious Model I: read",c.Info.Name=="Glorious Model I"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&c.Info.Max==19000&&c.Info.Toggles.Length==0&&!c.MsTrusted);
  Ok("Glorious Model I: request bytes, reading only",s.Log[0]=="A1-0B-03-00-00-00-00-00"&&s.Log[1]=="A1-0B-07-00-00-02-00-00"&&s.Log.All(l=>l.StartsWith("A1-0B-03")||l.StartsWith("A1-0B-07")));
  var was=(byte[])s.Block.Clone();MakerTests.Put(c,p=>{p.DPI=1650;p.Polling=500;p.LOD=1;return p;});var diff=Enumerable.Range(0,1041).Where(i=>was[i]!=s.Block[i]).ToArray();
  Ok("Glorious Model I: written, everything else kept",!c.Bad&&c.Base.DPI==1650&&c.Base.Polling==500&&c.Base.LOD==1&&diff.SequenceEqual(new[]{17,20,27,28,29,30,69}));
  // profile 2 | 500 Hz, 10 ms, no snap, 2 mm, 4 stages, stage 2 | 400, 1650 | first colour and its mark
  Ok("Glorious Model I: write bytes",BitConverter.ToString(s.Sent,0,30)=="A0-0D-1F-00-00-02-00-00-00-00-00-00-00-00-00-00-02-0A-00-01-04-02-90-01-90-01-72-06-72-06"&&BitConverter.ToString(s.Sent,50,10)=="01-02-03-01-01-11-12-13-01-02");
  s.Stall=2;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Glorious Model I: blank answer after a write, sent again",!c.Bad&&c.Base.DPI==400&&s.Stall==0);
  foreach(int v in new[]{100,19000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Glorious Model I: "+v+" DPI",!c.Bad&&c.Base.DPI==v&&(s.Block[27]|s.Block[28]<<8)==v);}
  s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=800;return p;});Ok("Glorious Model I: ignored change reported",c.Bad&&c.Base.DPI==19000);
  s=new SimGlorious();c=MakerTests.Make(s);Ok("Glorious Model I: debounce read",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"debounce"})&&c.Base.Ask("debounce",99)==10);was=(byte[])s.Block.Clone();MakerTests.Put(c,p=>{p.DPI=1650;p.Polling=500;return p.With("debounce",4);});diff=Enumerable.Range(0,1041).Where(i=>was[i]!=s.Block[i]).ToArray();Ok("Glorious Model I: debounce, DPI and polling together, the rest kept",!c.Bad&&c.Base.DPI==1650&&c.Base.Ask("debounce",99)==4&&s.Block[18]==4&&diff.SequenceEqual(new[]{17,18,27,28,29,30,69}));
  s.Log.Clear();MakerTests.Put(c,p=>p.With("debounce",16));Ok("Glorious Model I: debounce, exact bytes, one write",!c.Bad&&s.Block[18]==16&&s.Log.Count(l=>l.StartsWith("A0"))==1&&BitConverter.ToString(s.Sent,0,24)=="A0-0D-1F-00-00-02-00-00-00-00-00-00-00-00-00-00-02-10-00-00-04-02-90-01");s.Deaf=true;MakerTests.Put(c,p=>p.With("debounce",0));Ok("Glorious Model I: ignored debounce reported",c.Bad&&c.Base.Ask("debounce",99)==16);
  s=new SimGlorious();s.Block[25]=1;s.Block[29]=1;c=MakerTests.Make(s);s.Log.Clear();MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("Glorious Model I: different X and Y left alone",c.Bad&&!s.Log.Any(l=>l.StartsWith("A0")));
  s=new SimGlorious();s.Block[17]=3;c=MakerTests.Make(s);Ok("Glorious Model I: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  s=SimGlorious.First(0x36);c=MakerTests.Make(s);Ok("Glorious Model O: shown only",c.Info.Name=="Glorious Model O / O-"&&c.Info.View&&!c.MsTrusted&&c.Base.DPI==1600&&c.Base.Polling==1000);Ok("Glorious Model O: request bytes, reading only",s.Log.All(l=>l=="05-11-00-00-00-00-00-00"));
  s.Block[10]=0x83;s.Block[17]=9;s.Block[18]=11;c=MakerTests.Make(s);Ok("Glorious Model O: stages with X and Y",c.Base.DPI==1000&&c.Base.Polling==500);s.Block[9]=0x77;c=MakerTests.Make(s);Ok("Glorious Model O: unknown sensor not shown",c.Ms==null&&c.Items[0].Url!=null);
  s=SimGlorious.First(0xA000);s.Block[9]=0x0F;c=MakerTests.Make(s);Ok("Glorious Model O Eternal: 3389 sensor",c.Base.DPI==1500&&c.Info.Max==16000);
 }finally{MouseSession.Pace=pace;}}
}
