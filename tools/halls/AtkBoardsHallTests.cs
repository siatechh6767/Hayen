// ATK, EDGE, RS, VELOTA and MADLIONS keyboards against a simulated one.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class AtkBoardsHallTests{
 public static readonly Device[] Devices={new SimAtkBoardKeys().Device,new SimAtkBoardKeys(0x105C).Device,new SimAtkBoardKeys(0x1255).Device};
 static string Pad(string s){return s.PadRight(64,'0');}
 // the only messages the driver may ever send: which are reads, which are writes
 static bool IsRead(string x){return x.StartsWith("01")||x.StartsWith("12")||x.StartsWith("0841")||new[]{"029600","029603","029607","029624","029646"}.Contains(x.Substring(0,6));}
 static bool IsWrite(string x){return x.StartsWith("0741")||new[]{"039603","039607","039646","03964e"}.Contains(x.Substring(0,6));}
 public static void Run(Action<string,bool> Ok){
  var f=new SimAtkBoardKeys();var c=HallTests.Make(f);var every=new List<List<string>>{f.Log};Func<List<string>> sent=()=>f.Log.Where(x=>!IsRead(x)).ToList();
  Ok("ATK boards: found and drawn from its own keymap",c.Kb!=null&&c.Def.Name=="ATK RS7"&&c.Def.Keys.Count==82&&c.Def.Keys.Count(k=>k.Label=="Fn")==1&&c.Def.Keys.First(k=>k.Label=="W").Col==34);
  Ok("ATK boards: connecting only reads",f.Log.Count>0&&f.Log.All(IsRead));
  Ok("ATK boards: published read frames",f.Log.Contains(Pad("01"))&&f.Log.Contains(Pad("0296"))&&f.Log.Contains(Pad("029624"))&&f.Log.Contains(Pad("1200001c"))&&f.Log.Contains(Pad("12001c1c"))&&f.Log.Contains(Pad("0296030205"))&&f.Log.Contains(Pad("0296070205"))&&f.Log.Contains(Pad("029646"))&&f.Log.Contains(Pad("0841")));
  Ok("ATK boards: limits and values in micrometres",c.Mag.MaxAct==3400&&c.Mag.MinAct==100&&c.Mag.Step==20&&c.Mag.RtStep==10&&c.Mag.MinRt==10&&c.Mag.MaxRt==3400&&c.MagBase.Tunes.All(t=>t.Act==1500&&!t.Rapid&&t.Down==300&&t.Up==300));
  Ok("ATK boards: no SOCD and no dead zone offered",c.Mag.MaxPairs==0&&c.Mag.Modes.Length==0&&!c.Mag.HasTop&&!c.Mag.HasBottom);
  Ok("ATK boards: writes were never tried on hardware, so the owner is asked first",!c.Def.Safe&&!c.Trusted);
  f.Log.Clear();c.MarkAll(new[]{HallTests.Key(c,"R")});c.EditTune(t=>{t.Act=1200;return t;});c.ApplySwitches().Wait();Ok("ATK boards: nothing sent before that",f.Log.Count==0);c.ResetSwitches();
  c.Trust().Wait();c.ApplySwitches().Wait();Ok("ATK boards: no change, nothing sent",f.Log.Count==0);
  // R sits at row 2, column 4 and T at column 5, the key of the published frames
  HallTests.Put(c,new[]{"T"},t=>{t.Act=1240;t.Rapid=true;t.Down=300;t.Up=200;return t;});
  Ok("ATK boards: travel frame",sent().Count==2&&sent()[0]==Pad("039603020504d8"));Ok("ATK boards: rapid trigger frame matches the published one",sent()[1]==Pad("03960702050100c8012c")&&!c.Bad&&!c.MagDirty);
  Ok("ATK boards: other keys untouched",f.Travel.Where(x=>x.Key!=37).All(x=>x.Value[0]==5&&x.Value[1]==0xDC)&&f.Rapid.Where(x=>x.Key!=37).All(x=>x.Value.SequenceEqual(new byte[]{0,1,0x2C,1,0x2C})));
  f.Log.Clear();HallTests.Put(c,new[]{"T"},t=>{t.Act=1300;return t;});Ok("ATK boards: only the changed part is sent",sent().Count==1&&sent()[0]==Pad("03960302050514"));
  f.Log.Clear();c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(false);HallTests.Put(c,new[]{"T"},t=>{t.Act=1000;return t;});Ok("ATK boards: cancel writes nothing",sent().Count==0);c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);c.ResetSwitches();
  f.Deaf=7;HallTests.Put(c,new[]{"W","S"},t=>{t.Act=800;t.Rapid=true;return t;});Ok("ATK boards: a value that does not stick puts the earlier ones back",c.Bad&&f.Travel[34].SequenceEqual(new byte[]{5,0xDC})&&f.Travel[50].SequenceEqual(new byte[]{5,0xDC})&&f.Rapid[34][0]==0&&HallTests.At(c,"W").Act==1500);f.Deaf=-1;c.ResetSwitches();
  f.Refuse=7;HallTests.Put(c,new[]{"W"},t=>{t.Act=800;t.Rapid=true;return t;});Ok("ATK boards: a refusal puts travel back",c.Bad&&f.Travel[34].SequenceEqual(new byte[]{5,0xDC}));f.Refuse=-1;c.ResetSwitches();
  f.Mute=7;f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=800;t.Rapid=true;return t;});Ok("ATK boards: silence is asked again twice, then undone",c.Bad&&sent().Count(x=>x.StartsWith("039607220")||x.StartsWith("0396070202"))==4+2&&f.Travel[34].SequenceEqual(new byte[]{5,0xDC}));f.Mute=-1;c.ResetSwitches();
  f.Travel[34][1]=0xF0;f.Log.Clear();HallTests.Put(c,new[]{"W"},t=>{t.Act=800;return t;});Ok("ATK boards: changed elsewhere, so read again and not written",c.Bad&&sent().Count==0&&HallTests.At(c,"W").Act==1520);
  f.Log.Clear();c.SetRate(2000).Wait();Ok("ATK boards: rate frames match the published ones",sent().SequenceEqual(new[]{Pad("03964e01"),Pad("03964602")})&&c.Board.Rate==2000&&!c.Bad);
  f.Bounce=true;c.SetRate(8000).Wait();Ok("ATK boards: rate confirmed although its answer was lost",f.Hz==0&&c.Board.Rate==8000&&!c.Bad);f.Bounce=false;f.Deaf=0x46;c.SetRate(1000).Wait();Ok("ATK boards: rate that does not stick is reported",c.Bad&&c.Board.Rate==8000);f.Deaf=-1;
  var l=c.Board.Lights[0];Ok("ATK boards: light read",l.Bright==200&&l.Hue==171&&l.Sat==255&&!l.Many&&!c.Board.Zones[0].HasEffect&&!c.Board.Zones[0].HasSpeed);
  f.Log.Clear();HallTests.Light(c,x=>{x.Bright=90;x.Many=true;return x;});Ok("ATK boards: light keeps effect, speed, colour and the unknown byte",sent().SequenceEqual(new[]{Pad("0741065c030000ff5a01")})&&!c.LightDirty&&!c.Bad);
  // MAD68 HE: the captured answers have no travel range, so its unit cannot be known
  var g=new SimAtkBoardKeys(0x105C){Limits=new byte[12],Firmware=new byte[]{1,6}};var e=HallTests.Make(g);every.Add(g.Log);Ok("ATK boards: MAD68 HE without a travel range goes to the official page",e.Kb==null&&e.Items[0].Name=="MADLIONS MAD68 HE"&&e.Items[0].Url!=null&&g.Log.All(IsRead));
  g=new SimAtkBoardKeys(0x105C);e=HallTests.Make(g);every.Add(g.Log);Ok("ATK boards: MAD68 HE that reports its range is drawn with 68 keys",e.Kb!=null&&e.Def.Keys.Count==68&&e.Mag.MaxAct==3400&&!e.Def.Safe);
  g=new SimAtkBoardKeys(0x111E){Refuse=0x24};e=HallTests.Make(g);every.Add(g.Log);Ok("ATK boards: a board without magnetic switches goes to the official page",e.Kb==null&&e.Items[0].Url!=null&&e.Items[0].Name=="ATK A87 PRO"&&g.Log.All(IsRead));
  foreach(int id in new[]{0x1242,0x1255,0x12AD}){g=new SimAtkBoardKeys(id);e=HallTests.Make(g);Ok("ATK boards: receiver or unknown matrix gets nothing at all "+id.ToString("X4"),e.Kb==null&&e.Items[0].Url!=null&&g.Log.Count==0);}
  g=new SimAtkBoardKeys{Firmware=new byte[2]};e=HallTests.Make(g);every.Add(g.Log);Ok("ATK boards: wrong identity gets no writes",e.Kb==null&&g.Log.All(IsRead));
  g=new SimAtkBoardKeys();g.Map[(2*16+1)*2+1]=57;e=HallTests.Make(g);Ok("ATK boards: a key remapped to another's job is still its own key",e.Kb!=null&&e.Def.Keys.Count==82&&e.Def.Keys.Select(k=>k.X+":"+k.Y).Distinct().Count()==82);
  Ok("ATK boards: other products of the vendor are left alone",new[]{0x1176,0x9999}.All(x=>Hall.Of(new Device{Vendor=0x373B,Product=x,Page=0xFF60,Usage=0x61,Input=33,Output=33})==null)&&Hall.Of(new Device{Vendor=0x3434,Product=0x1044,Page=0xFF60,Usage=0x61,Input=33,Output=33})==null&&Enumerable.Range(0,0x10000).Count(AtkBoardKeys.Known)==108);
  Ok("ATK boards: nothing outside the short list was ever sent",every.SelectMany(x=>x).All(x=>IsRead(x)||IsWrite(x)));
 }
}
