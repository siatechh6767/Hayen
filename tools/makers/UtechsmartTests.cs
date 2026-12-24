using System;using System.Linq;using Hayen;
static class UtechsmartTests{
 public static readonly Device[] Devices={new SimUtechsmart().Device};
 public static void Run(Action<string,bool> Ok){
  UtechsmartMouse.Pace=0;var x=new SimUtechsmart();var c=MakerTests.Make(x);Ok("Venus MMO: read",c.Info.Name=="UtechSmart Venus MMO"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Max==16400&&c.Info.Safe);
  Ok("Venus MMO: request bytes, reading only",x.Log[0]=="F2-2C-00-01-00-00-00-00-00"&&x.Log[1]=="F2-00-01-04-00-00-00-00-00"&&x.Log.All(l=>l.StartsWith("F2")));
  var old=(byte[])x.Mem.Clone();MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=500;return p;});Ok("Venus MMO: written",!c.Bad&&c.Base.DPI==1600&&x.Mem[0x111]==36&&x.Mem[0x112]==0&&x.Mem[0x34]==2&&x.Log.Contains("F3-11-01-02-00-00-00-24-00")&&x.Log.Contains("F3-34-00-02-00-00-00-02-55")&&!x.Open5);
  Ok("Venus MMO: the rest untouched",Enumerable.Range(0,0x400).All(i=>x.Mem[i]==old[i]||i==0x111||i==0x34));
  foreach(var t in new[]{new[]{200,4,0},new[]{6200,140,0},new[]{6400,72,1},new[]{12400,140,1},new[]{12600,95,4},new[]{16200,122,4},new[]{16400,124,4}}){MakerTests.Put(c,p=>{p.DPI=t[0];return p;});Ok("Venus MMO: DPI "+t[0],!c.Bad&&c.Base.DPI==t[0]&&x.Mem[0x111]==t[1]&&x.Mem[0x112]==t[2]);}
  bool all=true;foreach(int v in c.Info.Allowed){MakerTests.Put(c,p=>{p.DPI=v;return p;});all&=!c.Bad&&c.Base.DPI==v;}Ok("Venus MMO: all "+c.Info.Allowed.Length+" DPI steps",all&&!x.Hung);
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Venus MMO: ignored change reported",c.Bad&&c.Base.DPI==16400);
  x=new SimUtechsmart{On=false};c=MakerTests.Make(x);Ok("Venus MMO: silent",c.Ms==null);x.On=true;c.Scan().Wait();Ok("Venus MMO: back",c.Ms!=null);
  x=new SimUtechsmart();x.Mem[0x102]=9;c=MakerTests.Make(x);Ok("Venus MMO: nonsense not shown",c.Ms==null&&c.Items[0].Url!=null);x=new SimUtechsmart();x.Mem[0x111]=5;c=MakerTests.Make(x);Ok("Venus MMO: unknown DPI code not shown",c.Ms==null);
 }
}
