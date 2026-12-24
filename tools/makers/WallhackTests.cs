using System;using System.Linq;using Hayen;
static class WallhackTests{
 public static readonly Device[] Devices={new SimWallhack().Device};
 public static void Run(Action<string,bool> Ok){
  var x=new SimWallhack();var c=MakerTests.Make(x);Ok("Wallhack: read",c.Info.Name=="Wallhack M-001"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&!c.Base.Hyper&&!c.Base.Snap&&!c.MsTrusted);
  Ok("Wallhack: request bytes, reading only",x.Log[0]=="00-00-A4-09-4D-00-00-00-00-00-00-00-00-00-00-00"&&x.Log.All(l=>l.Substring(6,2)=="A4"));
  var old=(byte[])x.Mem.Clone();MakerTests.Put(c,p=>{p.DPI=1600;p.Polling=8000;p.LOD=2;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});
  Ok("Wallhack: written",!c.Bad&&c.Base.DPI==1600&&x.Mem[79]==0x40&&x.Mem[80]==6&&x.Mem[104]==17&&x.Mem[110]==2&&x.Mem[111]==1&&x.Mem[112]==1&&x.Mem[113]==0&&x.Log.Contains("00-00-A5-09-4D-00-00-01-00-40-06-90-01-AA-BB-00"));
  Ok("Wallhack: the rest untouched",Enumerable.Range(0,256).All(i=>x.Mem[i]==old[i]||new[]{79,80,104,110,111,112,113}.Contains(i)));
  foreach(int hz in new[]{125,250,500,1000,2000,4000}){MakerTests.Put(c,p=>{p.Polling=hz;return p;});Ok("Wallhack: "+hz+" Hz",!c.Bad&&c.Base.Polling==hz);}Ok("Wallhack: 4000 Hz code",x.Mem[104]==9);
  foreach(int v in new[]{100,30000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok("Wallhack: DPI "+v,!c.Bad&&(x.Mem[79]|x.Mem[80]<<8)==v&&c.Base.DPI==v);}
  x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Wallhack: ignored change reported",c.Bad&&c.Base.DPI==30000);
  x=new SimWallhack{On=false};c=MakerTests.Make(x);Ok("Wallhack: asleep",c.Ms==null&&c.Items[0].Asleep);x.On=true;c.Poll().Wait();Ok("Wallhack: wakes up",c.Ms!=null&&c.Base.DPI==800);
  x=new SimWallhack();x.Mem[80]=0xFF;c=MakerTests.Make(x);Ok("Wallhack: nonsense not shown",c.Ms==null&&c.Items[0].Url!=null);
 }
}
