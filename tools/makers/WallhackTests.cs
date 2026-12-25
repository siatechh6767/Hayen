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
  x=new SimWallhack();c=MakerTests.Make(x);Ok("Wallhack: extra settings read in one go",string.Join(",",c.Info.Extras.Select(e=>e.Key))=="perf,angle,sleep"&&c.Base.Ask("sleep",9)==300&&c.Base.Ask("angle",9)==0&&c.Base.Ask("perf",9)==0&&x.Log.Contains("00-00-A4-10-68-00-00-00-00-00-00-00-00-00-00-00"));old=(byte[])x.Mem.Clone();
  MakerTests.Put(c,p=>{p.DPI=1600;p.Motion=false;return p.With("sleep",600).With("angle",-15).With("perf",1);});Ok("Wallhack: extra settings with the DPI, exact bytes",!c.Bad&&x.Log.Contains("00-00-A5-02-69-00-00-58-02-00-00-00-00-00-00-00")&&x.Log.Contains("00-00-A5-01-73-00-00-0F-00-00-00-00-00-00-00-00")&&x.Log.Contains("00-00-A5-01-74-00-00-01-00-00-00-00-00-00-00-00"));
  Ok("Wallhack: deep sleep, debounce and the rest untouched",Enumerable.Range(0,256).All(i=>x.Mem[i]==old[i]||new[]{79,80,105,106,113,115,116}.Contains(i)));MakerTests.Put(c,p=>p.With("sleep",0));Ok("Wallhack: sleep off keeps the time",!c.Bad&&x.Mem[114]==1&&x.Mem[105]==0x58&&c.Base.Ask("sleep",9)==0);MakerTests.Put(c,p=>p.With("sleep",60));Ok("Wallhack: sleep on again",!c.Bad&&x.Mem[114]==0&&x.Mem[105]==60&&x.Mem[106]==0);
  x=new SimWallhack{Old=true};c=MakerTests.Make(x);Ok("Wallhack: older firmware without them",c.Info.Extras.Length==0&&c.Base.DPI==800);x=new SimWallhack();x.Mem[115]=200;c=MakerTests.Make(x);Ok("Wallhack: noise from older firmware not offered",c.Info.Extras.Length==0&&c.Base.DPI==800);
 }
}
