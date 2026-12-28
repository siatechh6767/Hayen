using System;using System.Linq;using Hayen;
static class InstantTests{
 public static readonly Device[] Devices={new SimInstant().Device,new SimInstant{Redgear=true}.Device};
 public static void Run(Action<string,bool> Ok){
  InstantA825.Pace=RedgearX13.Pace=0;var x=new SimInstant();var c=MakerTests.Make(x);Ok("A825: read",c.Info.Name=="Instant A825 (Sades Kaze)"&&c.Base.DPI==1600&&c.Base.Polling==1000&&!c.Info.Safe&&!x.Window);
  Ok("A825: request bytes, nothing stored",x.Log.Take(4).SequenceEqual(new[]{"07-18-03-00-19-00-00-00","07-18-00-00-19-00-00-00","07-18-05-00-19-00-00-00","07-18-00-00-19-00-00-00"})&&!x.Log.Any(l=>l.StartsWith("07-18-09")||l.StartsWith("07-18-10"))&&!x.Saved);
  var old=(byte[])x.Mem.Clone();MakerTests.Put(c,p=>{p.DPI=6400;p.Polling=250;return p;});Ok("A825: written and kept",!c.Bad&&c.Base.DPI==6400&&x.Mem[0x13]==0xE4&&x.Mem[0x16]==0x1D&&x.Mem[0x1E]==3&&x.Saved&&x.Log.Contains("07-18-03-00-16-00-1D-00")&&x.Log.Contains("07-18-09-00-16-00-00-00"));
  Ok("A825: the rest untouched",Enumerable.Range(0,64).All(i=>x.Mem[i]==old[i]||i==0x13||i==0x16||i==0x1E));bool all=true;foreach(int st in new[]{2,3})foreach(int v in new[]{200,400,2000,2400,5600,12800}){x.Mem[0x18]=(byte)st;c=MakerTests.Make(x);MakerTests.Put(c,p=>{p.DPI=v;return p;});all&=!c.Bad&&c.Base.DPI==v;}Ok("A825: lowest to highest DPI, both halves of a byte",all&&(x.Mem[0x13]&0xF3)==0xE0);
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("A825: ignored change reported",c.Bad&&c.Base.DPI==12800);x=new SimInstant();x.Mem[0x16]=0xBD;c=MakerTests.Make(x);Ok("A825: unknown DPI code not shown",c.Ms==null&&c.Items[0].Url==null);x=new SimInstant();x.Mem[0x19]=0;c=MakerTests.Make(x);Ok("A825: nonsense not shown",c.Ms==null);
  x=new SimInstant{On=false};c=MakerTests.Make(x);Ok("A825: silent",c.Ms==null);
  x=new SimInstant{Redgear=true};old=(byte[])x.Block.Clone();c=MakerTests.Make(x);Ok("Redgear X13 Pro: read, nothing sent",c.Info.Name=="Redgear X13 Pro"&&c.Base.DPI==4000&&c.Base.Polling==1000&&x.Log.Count==0&&!c.Info.Safe);
  MakerTests.Put(c,p=>{p.DPI=1200;p.Polling=500;return p;});Ok("Redgear: written, colours untouched",!c.Bad&&c.Base.DPI==1200&&c.Base.Polling==500&&x.Log[0]=="03-02-02-31-00-FF-00-00"&&x.Block.Skip(3).SequenceEqual(old.Skip(3)));foreach(int v in new[]{400,4800}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Redgear: DPI "+v,!c.Bad&&c.Base.DPI==v);}
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=800;return p;});Ok("Redgear: ignored change reported",c.Bad);x=new SimInstant{Redgear=true};x.Block[1]=9;c=MakerTests.Make(x);Ok("Redgear: nonsense not shown",c.Ms==null&&c.Items[0].Url==null);
 }
}
