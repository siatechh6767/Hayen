// Everglide AE64 Max and Pro against a simulated one that follows the published frames.
using System;using System.Collections.Generic;using System.Linq;using System.Threading.Tasks;using Hayen;
static class EverglideHallTests{
 public static readonly Device[] Devices={new SimGlideKeys().Device,new SimGlideKeys(0x300A).Device};
 static bool Writes(string x){return x.StartsWith("02-02")||x.StartsWith("02-05-02")||x.StartsWith("04-02")||x.StartsWith("05-02")||x.StartsWith("06-02");}
 static string All(Dictionary<int,byte[]> d,params int[] not){return string.Join("|",d.Where(x=>!not.Contains(x.Key)).OrderBy(x=>x.Key).Select(x=>x.Key+":"+BitConverter.ToString(x.Value)));}
 public static void Run(Action<string,bool> Ok){
  var s=new SimGlideKeys();var c=HallTests.Make(s);
  Ok("AE64 Max: found, 64 keys from its factory keymap",c.Kb!=null&&c.Def.Name=="Everglide AE64 Max"&&c.Def.Keys.Count==64&&c.Def.Keys.Count(k=>k.Label=="Fn")==1&&HallTests.Key(c,"W")==2*21+2&&HallTests.Key(c,"Right")==5*21+14);
  Ok("AE64: asks who it is first and only reads",s.Log[0].StartsWith("01-02-00-00")&&!s.Log.Any(Writes)&&s.Bad==0);
  Ok("AE64: values and limits",c.MagBase.Tunes.All(t=>t.Act==1000&&t.Rapid&&t.Down==800&&t.Up==300&&t.Top==100&&t.Bottom==100)&&c.Mag.MaxAct==3310&&c.Mag.MinAct==100&&c.Mag.MaxRt==2000&&c.Mag.MaxDead==1000&&c.Mag.Step==10&&!c.Mag.HasRelease);
  Ok("AE64: rate and light read",c.Board.Rate==8000&&c.Board.Rates.SequenceEqual(new[]{250,500,1000,2000,4000,8000})&&c.Board.Zones.Count==2&&c.Board.Zones[0].Effects.Length==19&&c.Board.Zones[1].Effects.Length==5&&c.Board.Lights[0].Effect==1&&c.Board.Lights[0].Bright==80);
  s.Log.Clear();c.MarkAll(new[]{HallTests.Key(c,"W")});c.EditTune(t=>{t.Act=500;return t;});c.ApplySwitches().Wait();Ok("AE64: asks the owner first",!c.Trusted&&s.Log.Count==0);c.Trust().Wait();c.Ask=(h,t,o)=>Task.FromResult(false);c.ApplySwitches().Wait();Ok("AE64: cancel sends nothing",s.Log.Count==0);c.Ask=(h,t,o)=>Task.FromResult(true);c.ResetSwitches();
  // the recorded frame: Esc in normal mode, 1.5 mm
  s.Perf[100][0]=0;c.Scan().Wait();var rest=All(s.Perf,100);s.Log.Clear();HallTests.Put(c,new[]{"Esc"},t=>{t.Act=1500;return t;});var w=s.Log.Where(Writes).ToArray();
  Ok("AE64: published write frame byte for byte, then saved",w.Length==2&&w[0].StartsWith("04-02-01-00-00-DC-05-DC-05-E8-03-20-03-2C-01-64-00-64-00-00-01-90-30-EE-0C-14-50-00-00")&&w[1].StartsWith("02-02-02-00")&&!c.Bad&&!c.MagDirty);Ok("AE64: other keys untouched",All(s.Perf,100)==rest&&s.Adv.Values.All(a=>a[0]==0));
  s.Perf[202][0]=2;c.Scan().Wait();HallTests.Put(c,new[]{"W"},t=>{t.Act=300;t.Down=100;t.Up=150;t.Bottom=200;return t;});Ok("AE64: rapid trigger of W, its kind and sensor fields kept",BitConverter.ToString(s.Perf[202])=="02-D0-07-D0-07-2C-01-64-00-96-00-64-00-C8-00-00-01-90-30-EE-0C-14-50"&&!c.Bad);
  HallTests.Put(c,new[]{"W"},t=>{t.Rapid=false;return t;});Ok("AE64: rapid trigger off keeps the depth",s.Perf[202][0]==0&&s.Perf[202][1]==0x2C&&HallTests.At(c,"W").Act==300&&!c.Bad);HallTests.Put(c,new[]{"W"},t=>{t.Rapid=true;return t;});Ok("AE64: and on again",s.Perf[202][0]==1&&HallTests.At(c,"W").Act==300&&!c.Bad);
  s.Log.Clear();c.ApplySwitches().Wait();Ok("AE64: no change, nothing sent",s.Log.Count==0);
  int A=HallTests.Key(c,"A"),D=HallTests.Key(c,"D");var perf=All(s.Perf);s.Saved.Clear();HallTests.Pair(c,"A","D",0);
  Ok("AE64: SOCD on both keys",BitConverter.ToString(s.Adv[301])=="06-03-03-04-00-07-00-00-00-00"&&BitConverter.ToString(s.Adv[303])=="06-03-01-07-00-04-00-00-00-00"&&c.MagBase.Pairs.Count==1&&!c.Bad&&string.Join("",s.Saved)=="52");Ok("AE64: depths the firmware reset are put back",All(s.Perf)==perf);
  s.Adv[301][7]=s.Adv[303][7]=12;HallTests.Pair(c,"D","A",1);Ok("AE64: new rule, order and delay kept",s.Adv[303][9]==1&&s.Adv[301][9]==2&&s.Adv[301][7]==12&&c.MagBase.Pairs.Count==1&&c.MagBase.Pairs[0].A==D&&c.MagBase.Pairs[0].Mode==1&&!c.Bad);
  c=HallTests.Make(s);Ok("AE64: pair read after reconnecting",c.MagBase.Pairs.Count==1&&c.MagBase.Pairs[0].A==A&&c.Mag.Modes[c.MagBase.Pairs[0].Mode]==Magnet.Second);
  c.Trust().Wait();c.DropPair(c.MagDraft.Pairs[0]);c.ApplySwitches().Wait();Ok("AE64: SOCD removed",s.Adv.Values.All(a=>a[0]==0)&&All(s.Perf)==perf&&c.MagBase.Pairs.Count==0&&!c.Bad);
  s.Adv[301]=new byte[]{1,4,0,5,0,0,0,0,0,1,2,3,4,1,2,3};var adv=All(s.Adv);s.Log.Clear();HallTests.Pair(c,"A","D",0);Ok("AE64: key with another job refused, nothing written",c.Bad&&All(s.Adv)==adv&&!s.Log.Any(Writes));s.Adv[301]=new byte[]{0};
  s.Map[301]=0xF500;c.Scan().Wait();HallTests.Pair(c,"A","D",0);Ok("AE64: key that sends a macro refused",c.Bad&&s.Adv[303][0]==0);s.Map[301]=4;
  var s2=new SimGlideKeys{FailAdv=1};var c2=HallTests.Make(s2);perf=All(s2.Perf);HallTests.Pair(c2,"A","D",0);Ok("AE64: SOCD half done is undone",c2.Bad&&s2.Adv.Values.All(a=>a[0]==0)&&All(s2.Perf)==perf&&c2.MagBase.Pairs.Count==0);
  s2=new SimGlideKeys{FailPerf=2};c2=HallTests.Make(s2);HallTests.Put(c2,new[]{"Q","W","E","R"},t=>{t.Act=600;return t;});Ok("AE64: silence half way puts all keys back",c2.Bad&&All(s2.Perf)==perf&&c2.MagBase.Tunes.All(t=>t.Act==1000));
  s2=new SimGlideKeys{Forget=true};c2=HallTests.Make(s2);HallTests.Put(c2,new[]{"Q"},t=>{t.Act=600;return t;});Ok("AE64: a change that does not stick is reported",c2.Bad&&HallTests.At(c2,"Q").Act==1000);
  s2=new SimGlideKeys();s2.Perf[201][0]=7;c2=HallTests.Make(s2);HallTests.Put(c2,new[]{"Q"},t=>{t.Act=600;return t;});Ok("AE64: key in an unknown mode is not written",c2.Bad&&!s2.Log.Any(Writes));
  c=HallTests.Make(s);s.Log.Clear();HallTests.Light(c,l=>{l.Bright=60;return l;});Ok("AE64: published light frame, then saved",s.Log.Where(Writes).First().StartsWith("05-02-00-00-03-01-3C-32-00-02-00")&&s.Log.Last(Writes).StartsWith("02-02-03")&&!c.Bad&&!c.LightDirty);
  c.PickZone(1);HallTests.Light(c,l=>{l.Effect=2;l.Speed=10;return l;});Ok("AE64: edge strip",BitConverter.ToString(s.Lamp[1])=="01-02-50-0A-00-00"&&BitConverter.ToString(s.Lamp[0])=="03-01-3C-32-00-02"&&!c.Bad);
  s.Lamp[0][0]=0;c=HallTests.Make(s);HallTests.Light(c,l=>{l.Bright=40;return l;});Ok("AE64: light that was off comes on with brightness",s.Lamp[0][0]==3&&s.Lamp[0][2]==40&&!c.Bad);
  c.SetRate(4000).Wait();Ok("AE64: rate as published",s.Log.Any(x=>x.StartsWith("02-05-02-01-00"))&&s.Rate==1&&c.Board.Rate==4000&&!c.Bad);s.DropRate=true;c.SetRate(1000).Wait();Ok("AE64: rate without an answer is checked afterwards",s.Rate==3&&c.Board.Rate==1000&&!c.Bad);
  Ok("AE64: nothing unknown, no calibration, profile, macro or firmware command",s.Bad==0&&s.Log.All(x=>new[]{"01-02","02-02","02-05","02-08","02-0C","03-03","03-06","04-01","04-02","05-01","05-02","06-01","06-02"}.Contains(x.Substring(0,5))));
  s2=new SimGlideKeys(0x300A);c2=HallTests.Make(s2);Ok("AE64 Pro found",c2.Def.Name=="Everglide AE64 Pro"&&!c2.Trusted&&c2.Board.Zones[0].Effects.Length==20&&c2.Board.Zones[0].Effects[19]=="Effect 20");
  s2=new SimGlideKeys{BoardId=0x11};c2=HallTests.Make(s2);Ok("other board number: only asked who it is, page offered",c2.Kb==null&&s2.Log.All(x=>x.StartsWith("01-02"))&&c2.Items[0].Url=="https://www.everglide.com/");
  s2=new SimGlideKeys{Mode=255};c2=HallTests.Make(s2);Ok("keyboard in update mode is left alone",c2.Kb==null&&s2.Log.All(x=>x.StartsWith("01-02")));
  Func<int,int,bool> own=(v,p)=>new Device{Vendor=v,Product=p,Page=0xFFB0,Usage=1,Input=65,Output=65}.IsHall;Ok("other keyboards of this platform are not claimed",!own(0x1CA6,0x3001)&&!EverglideHalls.List[0].Owns(new Device{Vendor=0x38A6,Product=0x300D,Page=0xFFB0,Usage=1,Input=65,Output=65}));
 }}
