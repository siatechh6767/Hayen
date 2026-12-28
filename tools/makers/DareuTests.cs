using System;using System.Linq;using Hayen;
static class DareuTests{
 public static readonly Device[] Devices={new SimDareu().Device};
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  var x=new SimDareu();var c=MakerTests.Make(x);Ok("Dareu A950 PRO: read",c.Info.Name=="Dareu A950 PRO Mg"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Rates.Last()==4000&&c.Info.Max==26000&&c.Info.Lods==null&&!c.MsTrusted);
  Ok("Dareu A950 PRO: request bytes, reading only",x.Log.Contains("08-08-00-00-00-06-00-00-00-00-00-00-00-00-00-00-3F")&&x.Log.All(l=>l.Substring(3,2)!="07"));
  var want=(byte[])x.Memory.Clone();want[0]=0x20;want[1]=0x35;want[16]=want[17]=63;want[19]=0xD7;MakerTests.Put(c,p=>{p.DPI=3200;p.Polling=4000;return p;});Ok("Dareu A950 PRO: written, other stages kept",!c.Bad&&c.Base.DPI==3200&&c.Base.Polling==4000&&x.Memory.SequenceEqual(want)&&x.Log.Contains("08-07-00-00-10-04-3F-3F-00-D7-00-00-00-00-00-00-DD"));
  foreach(int d in new[]{100,12800,12850,25600,25650,26000}){int v=d;MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Dareu A950 PRO: "+d+" DPI",!c.Bad&&c.Base.DPI==d);}Ok("Dareu A950 PRO: high part",x.Memory[16]==7&&x.Memory[18]==0x88);
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Dareu A950 PRO: ignored change reported",c.Bad&&c.Base.DPI==26000);
  x=new SimDareu();Ok("Dareu: battery, request bytes",Cell(MakerTests.Make(x),82,false)&&x.Log.Contains("08-04-00-00-00-00-00-00-00-00-00-00-00-00-00-00-49"));foreach(int z in new[]{1,2}){x.Plug=(byte)z;Ok("Dareu: battery charging, state "+z,Cell(MakerTests.Make(x),82,true));}x.Plug=3;Ok("Dareu: battery, unknown state",Cell(MakerTests.Make(x),82,null));x.Cell=200;Ok("Dareu: nonsense battery is not shown, the rest is",Bare(MakerTests.Make(x)));
  x=new SimDareu{On=false};c=MakerTests.Make(x);Ok("Dareu receiver: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("Dareu receiver: wakes up",c.Ms!=null&&c.Base.DPI==800);
  x=new SimDareu{Pid=0x1117};x.Memory[19]=0;c=MakerTests.Make(x);Ok("Dareu: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);
  x=new SimDareu{Pid=0x1154};c=MakerTests.Make(x);Ok("Dareu A950 Wing: read",c.Info.Name=="Dareu A950 Wing"&&c.Info.Max==30000&&c.Info.Rates.Last()==8000);x=new SimDareu{Pid=0x1154,Mid=2};c=MakerTests.Make(x);Ok("Dareu A950 Wing: another mouse behind the receiver is left alone",c.Ms==null&&c.Items[0].Url!=null);
  foreach(int pid in new[]{0x1114,0x1117,0x1154,0x1196}){x=new SimDareu{Pid=pid};c=MakerTests.Make(x);string n="Dareu "+pid.ToString("x4")+": ";Ok(n+"sleep read",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"sleep"})&&c.Base.Ask("sleep",9)==300&&x.Log.Contains("08-08-00-00-B5-04-00-00-00-00-00-00-00-00-00-00-8C"));
   want=(byte[])x.Memory.Clone();want[16]=want[17]=31;want[19]=0x17;want[183]=240;want[184]=0x65;MakerTests.Put(c,p=>{p.DPI=1600;return p.With("sleep",2400);});Ok(n+"sleep written with DPI, exact bytes, all else untouched",!c.Bad&&x.Memory.SequenceEqual(want)&&x.Log.Contains("08-07-00-00-B7-02-F0-65-00-00-00-00-00-00-00-00-38"));}
  want[181]=0;want[182]=0x55;MakerTests.Put(c,p=>p.With("sleep",0));Ok("Dareu: sleep off, time kept",!c.Bad&&c.Base.Ask("sleep",9)==0&&x.Memory.SequenceEqual(want));MakerTests.Put(c,p=>p.With("sleep",60));Ok("Dareu: sleep on again",!c.Bad&&x.Memory[181]==1&&x.Memory[182]==0x54&&x.Memory[183]==6&&x.Memory[184]==0x4F);
  x.Deaf=true;MakerTests.Put(c,p=>p.With("sleep",180));Ok("Dareu: ignored sleep time reported",c.Bad&&c.Base.Ask("sleep",9)==60);foreach(var t in new[]{new byte[]{1,0x54,31,0x36},new byte[]{1,0x54,30,0},new byte[]{2,0x53,30,0x37}}){x=new SimDareu();t.CopyTo(x.Memory,181);c=MakerTests.Make(x);Ok("Dareu: odd sleep record not offered "+BitConverter.ToString(t),c.Ms!=null&&c.Info.Extras.Length==0&&c.Base.DPI==800);}
 }
}
