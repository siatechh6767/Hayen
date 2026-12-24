using System;using System.Linq;using Hayen;
static class HecateTests{
 public static readonly Device[] Devices={new SimHecate().Device,new SimHecate{Pid=0x706B}.Device};
 public static void Run(Action<string,bool> Ok){
  foreach(int pid in new[]{0x706E,0x706B}){var x=new SimHecate{Pid=pid};string n="HECATE G3M Pro "+pid.ToString("x")+": ";var c=MakerTests.Make(x);Ok(n+"read",c.Info.Name=="HECATE G3M Pro"&&c.Base.DPI==1600&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Info.Max==26000&&c.Info.Min==50&&c.Info.Safe&&!x.Opened&&x.Left==0);
   Ok(n+"request bytes, reading only",x.Log[pid==0x706E?1:0]=="01-00-01-00-00-00-00-00-00-00-00-00"&&x.Log.Contains("1B-00-03-18-00-00-00-00-00-00-00-00")&&x.Log.Contains("73-00-05-18-56-00-00-00-00-00-00-00")&&x.Log.All(l=>new[]{"AA","01","02","03","05","1A"}.Contains(l.Substring(6,2)))&&x.Log.Any(l=>l.Substring(6,2)=="AA")==(pid==0x706E));
   var old=(byte[])x.Mem.Clone();MakerTests.Put(c,p=>{p.DPI=3000;p.Polling=500;p.LOD=2;return p;});Ok(n+"written",!c.Bad&&c.Base.DPI==3000&&c.Base.Polling==500&&x.Running==500&&x.Mem[86+34]==59&&x.Mem[86+35]==0&&x.Mem[86+80]==2&&x.Log.Contains("2C-00-29-01-00-00-00-02-00-00-00-00")&&!x.Opened);
   Ok(n+"the rest untouched",Enumerable.Range(0,430).All(i=>x.Mem[i]==old[i]||i==86+11||i==86+34||i==86+80));foreach(int v in new[]{50,26000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok(n+"DPI "+v,!c.Bad&&c.Base.DPI==v&&(x.Mem[86+34]|x.Mem[86+35]<<8)==v/50-1);}
   x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok(n+"ignored change reported",c.Bad&&c.Base.DPI==26000&&x.Left==0);}
  // command 1A, six bytes: 1A+06=20
  foreach(int pid in new[]{0x706E,0x706B}){bool cable=pid==0x706B;string n="HECATE "+pid.ToString("x")+" battery: ";foreach(var t in new[]{new{S=0,C=cable?(bool?)null:false},new{S=1,C=cable?true:(bool?)null},new{S=2,C=(bool?)true},new{S=9,C=(bool?)null}}){var z=new SimHecate{Pid=pid,Plug=t.S};var c=MakerTests.Make(z);Ok(n+"level, state "+t.S,c.MsPower!=null&&c.MsPower.Percent==82&&c.MsPower.Charging==t.C&&z.Log.Count(l=>l=="20-00-1A-06-00-00-00-00-00-00-00-00")==1&&!z.Opened&&z.Left==0);}
   foreach(int v in new[]{0,101}){var z=new SimHecate{Pid=pid,Cell=v};var c=MakerTests.Make(z);Ok(n+v+" is not shown, DPI is",c.MsPower==null&&c.Base.DPI==1600);}}
  var y=new SimHecate{On=false};var k=MakerTests.Make(y);Ok("HECATE: asleep behind its receiver",k.Ms==null&&k.Items[0].Asleep&&!y.Opened);y.On=true;k.Poll().Wait();Ok("HECATE: wakes up",k.Ms!=null);
  y=new SimHecate();y.Head[9]=1;k=MakerTests.Make(y);Ok("HECATE: another sensor left alone, talk closed",k.Ms==null&&k.Items[0].Url!=null&&!y.Opened);y=new SimHecate();y.Mem[86+12]=6;k=MakerTests.Make(y);Ok("HECATE: nonsense not shown",k.Ms==null);y=new SimHecate();y.Mem[86+11]=4;k=MakerTests.Make(y);Ok("HECATE: a rate set elsewhere is shown",k.Base.Polling==2000);
 }
}
