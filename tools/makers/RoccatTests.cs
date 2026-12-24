using System;using System.Linq;using Hayen;
static class RoccatTests{
 public static readonly Device[] Devices=new[]{0x2C8E,0x2C92,0x2C8B}.Select(p=>new SimRoccat(p).Device).ToArray();
 static bool Only(byte[] a,byte[] b,params int[] at){return Enumerable.Range(0,a.Length).Where(i=>a[i]!=b[i]).All(i=>at.Contains(i));}
 public static void Run(Action<string,bool> Ok){
  SimRoccat s;Core c;byte[] old,table;
  foreach(int pid in new[]{0x2C8E,0x2C92}){bool air=pid==0x2C8E;string n="Roccat Kone Pro Air "+(air?"receiver: ":"cable: ");s=new SimRoccat(pid){On=!air};c=MakerTests.Make(s);if(air){Ok(n+"asleep",c.Ms==null&&c.Items[0].Asleep);s.On=true;c.Poll().Wait();}
   Ok(n+"read",c.Ms!=null&&c.Info.Name=="ROCCAT Kone Pro Air"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==0&&!c.MsTrusted);Ok(n+"request bytes, reading only",s.Log[0]=="90-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"&&s.Log[1]=="90-00-04-00-18-25-51-32-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"&&s.Log.All(l=>l.StartsWith("90-")));
   old=s.Block;table=(byte[])s.Table.Clone();MakerTests.Put(c,p=>{p.DPI=1650;p.Polling=125;p.LOD=1;return p;});Ok(n+"written, exact bytes",!c.Bad&&s.Log.Contains("10-11-06-00-02-06-07-08-09-0A-00-00-00-00-00-00-00-00-00-00-00-00-00-00")&&s.Log.Contains("10-50-14-00-02-03-01-01-08-00-21-00-20-00-40-00-80-00-07-15-05-63-62-04"));Ok(n+"rest of the block and the profile table kept",Only(old,s.Block,1,6,7,14,16)&&s.Block[16]==5&&s.Table.SequenceEqual(table));
   foreach(int v in new[]{50,19000}){int t=v;MakerTests.Put(c,p=>{p.DPI=t;return p;});Ok(n+v+" DPI",!c.Bad&&(s.Block[6]|s.Block[7]<<8)*50==v);}
   s.Lost=1;MakerTests.Put(c,p=>{p.DPI=800;return p;});Ok(n+"a lost request is repeated",!c.Bad&&s.Block[6]==16);old=s.Block;s.Half=true;MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok(n+"a block that reads back different is put back",c.Bad&&s.Block.SequenceEqual(old));
   s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok(n+"ignored change reported",c.Bad&&s.Block.SequenceEqual(old));}
  s=new SimRoccat(0x2C92);s.Block[14]=8;c=MakerTests.Make(s);MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("Roccat Kone Pro Air: own lift calibration stays",!c.Bad&&c.Info.Lods==null&&s.Block[14]==8);s=new SimRoccat(0x2C92){Junk=true};c=MakerTests.Make(s);Ok("Roccat Kone Pro Air: a reply that makes no sense is not shown",c.Ms==null&&c.Items[0].Url!=null);

  s=new SimRoccat(0x2C8E);c=MakerTests.Make(s);Ok("Roccat Kone Pro Air: battery",Power.Of(73,false).Same(c.MsPower)&&s.Log.Contains("90-0A-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00-00"));Ok("Roccat Kone Pro Air: charging",Power.Of(100,true).Same(MakerTests.Make(new SimRoccat(0x2C92){Cell=100,Plug=1}).MsPower)&&Power.Of(73).Same(MakerTests.Make(new SimRoccat(0x2C92){Plug=3}).MsPower));
  c=MakerTests.Make(new SimRoccat(0x2C8E){Cell=255});Ok("Roccat Kone Pro Air: battery nonsense not shown, the rest is",c.MsPower==null&&c.Base.DPI==800);s=new SimRoccat(0x2C8B);c=MakerTests.Make(s);Ok("Roccat Kone XP: no battery, not asked",c.MsPower==null&&s.Log.All(l=>l.StartsWith("04-")));
  s=new SimRoccat(0x2C8B);s.Block[0x13]=8;s.Seal();c=MakerTests.Make(s);Ok("Roccat Kone XP: read",c.Ms!=null&&c.Info.Name=="ROCCAT Kone XP"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Info.Lods==null&&!c.MsTrusted);Ok("Roccat Kone XP: request bytes, reading only",s.Log.All(l=>l.StartsWith("04-02-80-00-00")));
  old=s.Block;MakerTests.Put(c,p=>{p.DPI=1650;p.Polling=500;return p;});Ok("Roccat Kone XP: written, exact bytes",!c.Bad&&s.Log.Any(l=>l.StartsWith("06-AE-02-15-1C-1F-01-08-00-21-00-20-00-40-00-80-00-08-00-21-00-20-00-40-00-80-00-BD-C4-02")));Ok("Roccat Kone XP: rest of the block kept",Only(old,s.Block,9,10,0x13,0x14,0x1D,172,173));Ok("Roccat Kone XP: only reports 4 and 6 sent",s.Log.All(l=>l.StartsWith("04-")||l.StartsWith("06-")));
  foreach(int v in new[]{50,19000}){int t=v;MakerTests.Put(c,p=>{p.DPI=t;return p;});Ok("Roccat Kone XP: "+v+" DPI",!c.Bad&&(s.Block[9]|s.Block[10]<<8)*50==v);}s.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok("Roccat Kone XP: ignored change reported",c.Bad&&(s.Block[9]|s.Block[10]<<8)*50==19000);
  s=new SimRoccat(0x2C8B){Junk=true};c=MakerTests.Make(s);Ok("Roccat Kone XP: a wrong checksum is not shown",c.Ms==null&&c.Items[0].Url!=null);
 }
}
