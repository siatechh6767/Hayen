// Redragon K721WRB, against a simulated keyboard built from the published byte layout.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class RedragonKeysHallTests{
 public static readonly Device[] Devices={new SimRedragonKeys().Device};
 public static void Run(Action<string,bool> Ok){
  const string N="K721WRB: ";var f=new SimRedragonKeys();f.Keys[46]=new[]{12,1,1,3,3};f.Keys[80]=new[]{0,20,20,0,0};var c=HallTests.Make(f);
  Ok(N+"found, 81 keys, no confirmation needed on the checked build",c.Kb!=null&&c.Def.Name=="Redragon K721WRB"&&c.Def.Keys.Count==81&&c.Def.Safe&&c.Trusted&&!c.Board.View&&!c.Board.Remap&&c.Def.Id=="04167372-k721wrb"&&c.Def.Height<7);
  Ok(N+"connecting only reads",f.Writes==0&&f.Bad.Count==0&&f.Log.Count>84);
  Ok(N+"limits and values",c.Mag.Step==100&&c.Mag.MinAct==100&&c.Mag.MaxAct==4000&&c.Mag.MaxRt==2000&&!c.Mag.HasRelease&&c.Mag.MaxPairs==0&&c.Mag.Modes.Length==0&&HallTests.At(c,"Q").Act==500&&HallTests.At(c,"Q").Down==100&&HallTests.At(c,"Q").Up==200&&HallTests.At(c,"Q").Rapid&&HallTests.At(c,"W").Down==300&&!HallTests.At(c,"Enter").Rapid&&HallTests.At(c,"Enter").Act==2000);
  Ok(N+"rate and light",c.Board.Rate==8000&&c.Board.Rates.Length==4&&c.Board.Zones.Count==1&&c.Board.Zones[0].Effects.Length==15&&c.Board.Zones[0].MaxBright==4&&c.Board.Lights[0].Effect==2&&c.Board.Lights[0].Speed==3&&c.Board.Lights[0].Many);
  var before=f.Keys.Select(k=>(int[])k.Clone()).ToArray();f.Log.Clear();HallTests.Put(c,new[]{"D"},t=>{t.Act=100;t.Rapid=true;t.Down=100;t.Up=300;return t;});
  var sent=f.Log.Where(x=>x.StartsWith("21-00-00-00-18-0D")).ToArray();string cap="21-00-00-00-18-0D-00-00-00-00-08-"+string.Concat(Enumerable.Repeat("00-",17))+"01-01-01-03-00-00-00-00-00-00-00-00";
  Ok(N+"captured write of D matched byte for byte",sent.Length==1&&sent[0].StartsWith(cap)&&f.Keys[70].SequenceEqual(new[]{13,1,1,1,3})&&!c.Bad&&!c.MagDirty);
  Ok(N+"no other key changed",Enumerable.Range(0,132).All(i=>i==70||f.Keys[i].SequenceEqual(before[i])));
  int w=f.Writes;c.ApplySwitches().Wait();Ok(N+"no change, nothing written",f.Writes==w);
  c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=900;return t;});c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(false);c.ApplySwitches().Wait();Ok(N+"cancel writes nothing",f.Writes==w&&c.MagDirty);c.ResetSwitches();c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);
  HallTests.Put(c,new[]{"W"},t=>{t.Down=t.Up=500;return t;});Ok(N+"linked key stays linked",f.Keys[46].SequenceEqual(new[]{12,1,1,5,5}));HallTests.Put(c,new[]{"W"},t=>{t.Up=700;return t;});Ok(N+"different distances unlink it",f.Keys[46].SequenceEqual(new[]{13,1,1,5,7})&&!c.Bad);
  HallTests.Put(c,new[]{"Enter"},t=>{t.Act=1500;return t;});Ok(N+"unused distances kept as read",f.Keys[80].SequenceEqual(new[]{0,15,15,0,0})&&!c.Bad&&!c.MagDirty);
  HallTests.Put(c,new[]{"Enter"},t=>{t.Rapid=true;return t;});Ok(N+"rapid trigger on gets valid distances",f.Keys[80].SequenceEqual(new[]{13,15,15,1,1})&&!c.Bad);HallTests.Put(c,new[]{"Enter"},t=>{t.Rapid=false;return t;});Ok(N+"and off again",f.Keys[80].SequenceEqual(new[]{0,15,15,1,1})&&!c.Bad);
  // trouble on the way
  before=f.Keys.Select(k=>(int[])k.Clone()).ToArray();f.Deaf=69;HallTests.Put(c,new[]{"A","S"},t=>{t.Act=1200;return t;});Ok(N+"unconfirmed change: both keys put back and reported",c.Bad&&Enumerable.Range(0,132).All(i=>f.Keys[i].SequenceEqual(before[i]))&&HallTests.At(c,"A").Act==500);f.Deaf=-1;
  c.ResetSwitches();f.MuteAt=f.Writes+2;HallTests.Put(c,new[]{"A","S"},t=>{t.Act=1300;return t;});Ok(N+"no answer: put back over a fresh connection",c.Bad&&Enumerable.Range(0,132).All(i=>f.Keys[i].SequenceEqual(before[i])));f.MuteAt=-1;
  c.ResetSwitches();f.Keys[68][0]=11;c.Scan().Wait();w=f.Writes;HallTests.Put(c,new[]{"A","S"},t=>{t.Act=1400;return t;});Ok(N+"key in an unknown mode refused before anything is sent",c.Bad&&f.Writes==w&&f.Keys[68][0]==11);f.Keys[68][0]=13;f.Keys[68][2]=9;c.Scan().Wait();HallTests.Put(c,new[]{"A"},t=>{t.Act=1400;return t;});Ok(N+"key with two actuation points refused",c.Bad&&f.Writes==w);f.Keys[68][2]=5;c.Scan().Wait();
  // rate
  f.Log.Clear();c.SetRate(4000).Wait();Ok(N+"rate",f.Rate==4&&c.Board.Rate==4000&&f.Log.Any(x=>x.StartsWith("21-00-00-00-00-09-01-04-00")));f.DeafRate=true;c.SetRate(1000).Wait();Ok(N+"rate not taken is reported",c.Bad&&c.Board.Rate==4000);f.DeafRate=false;
  // light
  f.Log.Clear();HallTests.Light(c,l=>{l.Bright=3;return l;});Ok(N+"brightness changes one byte",f.Log.Any(x=>x.StartsWith("07-00-00-00-0E-02-03-03-FF-00-00-00-00-09-05-01-00-00-00"))&&f.Lamp.SequenceEqual(new byte[]{2,3,3,255,0,0,0,0,9,5,1,0})&&!c.Bad&&!c.LightDirty);
  HallTests.Light(c,l=>{l.Effect=255;return l;});Ok(N+"off keeps the effect",f.Lamp[11]==1&&f.Lamp[0]==2&&c.Board.Lights[0].Effect==255&&!c.Bad);HallTests.Light(c,l=>{l.Effect=4;return l;});Ok(N+"radar, on again, direction it knows",f.Lamp[0]==4&&f.Lamp[9]==6&&f.Lamp[11]==0&&!c.Bad&&!c.LightDirty);
  HallTests.Light(c,l=>{l.Hue=85;l.Sat=255;return l;});Ok(N+"colour, second colour kept",f.Lamp[3]<5&&f.Lamp[4]==255&&f.Lamp[8]==9&&f.Lamp[9]==6&&!c.Bad);bool all=true;foreach(int e in c.Board.Zones[0].Values){int x=e;HallTests.Light(c,l=>{l.Effect=x;return l;});all&=!c.Bad&&c.Board.Lights[0].Effect==x;}Ok(N+"every effect confirmed",all);
  HallTests.Light(c,l=>{l.Effect=2;return l;});var lamp=(byte[])f.Lamp.Clone();f.DeafLamp=true;HallTests.Light(c,l=>{l.Bright=1;return l;});Ok(N+"light not taken is reported",c.Bad&&f.Lamp.SequenceEqual(lamp));f.DeafLamp=false;
  Ok(N+"nothing outside the known commands was ever sent",f.Bad.Count==0);
  // other builds and other products
  foreach(var g in new[]{new SimRedragonKeys{Firmware="V1_14_00"},new SimRedragonKeys{Build="Aug 20 2024,13:42:28"}}){c=HallTests.Make(g);Ok(N+"another build is shown, not changed",c.Kb!=null&&c.Board.View&&!c.Def.Safe&&!c.Trusted&&c.Board.Rates.Length==0&&c.Board.Url!=null);HallTests.Put(c,new[]{"D"},t=>{t.Act=100;return t;});HallTests.Light(c,l=>{l.Bright=3;return l;});
   bool no=false;try{c.Mag.Write(new SimBus{Keyboard=false,Mouse=false,Fake=g},g.Device,c.MagDraft,c.MagBase);}catch{no=true;}Ok(N+"nor by the driver itself",no&&g.Writes==0&&g.Bad.Count==0);}
  var other=new SimRedragonKeys{Product="7502USHEXYXK721JCARGB"};c=HallTests.Make(other);Ok(N+"another product on the same number gets one question and no more",c.Kb==null&&!c.Items[0].Ready&&c.Items[0].Url!=null&&other.Writes==0&&other.Log.All(x=>x.StartsWith("0D-00-00")));
 }}
