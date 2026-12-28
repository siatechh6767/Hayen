// SteelSeries Apex Pro against simulated keyboards.
using System;using System.Collections.Generic;using System.Linq;using Hayen;
static class ApexHallTests{
 public static readonly Device[] Devices={new SimApexKeys().Device,new SimApexKeys(0x1628).Device,new SimApexKeys(0x161E).Device,new Device{Vendor=0x1038,Product=0x1630,Page=0xFFC0,Usage=1,Input=65,Output=65,Feature=643}};
 static bool Reading(SimApexKeys f){return f.Bad.Count==0&&f.Log.All(l=>l.StartsWith("90-00")||l.StartsWith("F2-00")||l.StartsWith("B8-6")||l.StartsWith("83-01-80"));}
 static int Writes(SimApexKeys f){return f.Log.Count(l=>l.StartsWith("38-")||l.StartsWith("03-")||l.StartsWith("02-"));}
 static string Hex(byte[] b,int n){return BitConverter.ToString(b,0,n);}
 public static void Run(Action<string,bool> Ok){
  // ---- TKL Gen 3 ----
  var f=new SimApexKeys();f.Levels[0x04]=new byte[]{8,7};f.Levels[0x32]=new byte[]{47,42};f.Modes[0x05]=3;f.Sense[0x06]=77;f.Levels[0x1D]=new byte[]{219,213};var c=HallTests.Make(f);
  Ok("Apex Gen 3 is found and drawn",c.Kb!=null&&c.Def.Name=="SteelSeries Apex Pro TKL Gen 3"&&c.Def.Keys.Count()==61&&c.MagBase.Tunes.Length==61);Ok("Apex Gen 3 connecting only reads",Reading(f)&&f.Log.Count>3);
  Ok("Apex Gen 3 firmware 1.19.7 is the measured one",c.Def.Safe&&c.Trusted&&!c.Board.View);Ok("Apex hides SOCD, lighting and rate",c.Mag.MaxPairs==0&&c.Mag.Modes.Length==0&&c.Board.Zones.Count==0&&c.Board.Rates.Length==0);
  Ok("Apex Gen 3 levels become depths",HallTests.At(c,"S").Act==1800&&HallTests.At(c,"A").Act==500&&HallTests.At(c,"Z").Act==4000&&HallTests.At(c,"S").Down==200&&!HallTests.At(c,"B").Rapid);
  f.Log.Clear();f.Sent.Clear();c.MarkAll(new[]{HallTests.Key(c,"S")});c.ApplySwitches().Wait();Ok("Apex no change writes nothing",Writes(f)==0);
  c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(false);HallTests.Put(c,new[]{"S"},t=>{t.Act=600;return t;});Ok("Apex cancel writes nothing",Writes(f)==0);c.Ask=(h,t,o)=>System.Threading.Tasks.Task.FromResult(true);c.ResetSwitches();
  HallTests.Put(c,new[]{"S"},t=>{t.Act=600;t.Rapid=true;t.Down=t.Up=300;return t;});
  Ok("Apex key gets the measured levels, mode 2 and 0.3 mm",f.Levels[0x16].SequenceEqual(new byte[]{10,8})&&f.Modes[0x16]==2&&f.Sense[0x16]==3);
  Ok("Apex other keys keep their exact bytes",f.Levels[4].SequenceEqual(new byte[]{8,7})&&f.Levels[0x32].SequenceEqual(new byte[]{47,42})&&f.Modes[5]==3&&f.Sense[6]==77&&f.Levels.Count(x=>x.Value[0]==40)==64&&f.Modes.Count(x=>x.Value==0)==66);
  Ok("Apex sends each table once",Writes(f)==3&&f.Bad.Count==0);var act=f.Sent.First(m=>m[1]==0x38&&m[2]==0x61);Ok("Apex actuation frame has the documented shape",act.Length==645&&Hex(act,14)=="00-38-61-44-00-04-08-07-05-28-25-06-28-25"&&act[206]==0xF0&&act.Skip(209).All(x=>x==0));
  Ok("Apex result is read back",HallTests.At(c,"S").Act==600&&HallTests.At(c,"S").Rapid&&HallTests.At(c,"S").Up==300&&!c.MagDirty);
  f.Modes[5]=0;f.Sense[6]=2;c=HallTests.Make(f);f.Sent.Clear();HallTests.Put(c,c.Def.Keys.Select(k=>k.Label).Distinct().ToArray(),t=>{t.Rapid=true;return t;});Ok("Apex rapid trigger frame starts as SteelSeries' own does",f.Sent.Any(m=>Hex(m,8)=="00-38-62-44-04-02-05-02"));Ok("Apex only the mode table is sent",f.Sent.Count(m=>m[1]==0x38)==1);
  f=new SimApexKeys();c=HallTests.Make(f);bool every=true;for(int mm=1;mm<=40;mm++){HallTests.Put(c,new[]{"S"},t=>{t.Act=mm*100;return t;});every&=HallTests.At(c,"S").Act==mm*100&&!c.Bad&&f.Levels[0x16][1]<=f.Levels[0x16][0];}Ok("Apex every depth from 0.1 to 4.0 mm comes back as sent",every);
  f.Levels[0x1D]=new byte[]{219,213};f.Levels[4]=new byte[]{8,7};c=HallTests.Make(f);HallTests.Put(c,new[]{"Z","A"},t=>{t.Rapid=true;return t;});Ok("Apex rapid trigger alone leaves the depth as it was",f.Levels[0x1D][0]==219&&f.Levels[4].SequenceEqual(new byte[]{8,7})&&f.Modes[4]==2);
  f=new SimApexKeys();f.Modes[5]=3;c=HallTests.Make(f);HallTests.Put(c,new[]{"B"},t=>{t.Rapid=true;return t;});Ok("Apex key with another release feature is left alone",Writes(f)==0&&f.Modes[5]==3);
  f=new SimApexKeys();c=HallTests.Make(f);f.Fail=1;HallTests.Put(c,new[]{"S"},t=>{t.Act=1000;return t;});Ok("Apex refused write reports and keeps the old value",f.Levels[0x16][0]==40&&HallTests.At(c,"S").Act==1800&&c.Bad);
  f=new SimApexKeys();c=HallTests.Make(f);f.Deaf=true;HallTests.Put(c,new[]{"S"},t=>{t.Act=1000;return t;});Ok("Apex ignored write is noticed",f.Sent.Count(m=>m[1]==0x38)==2&&HallTests.At(c,"S").Act==1800&&c.Bad);
  f=new SimApexKeys{Firm="1.20.0"};c=HallTests.Make(f);Ok("Apex other firmware asks the owner first",c.Kb!=null&&!c.Def.Safe&&!c.Trusted);c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=600;return t;});c.ApplySwitches().Wait();Ok("Apex nothing is sent before that",Writes(f)==0);HallTests.Put(c,new[]{"S"},t=>{t.Act=600;return t;});Ok("Apex works after it",f.Levels[0x16][0]==10);
  f=new SimApexKeys{Region=1};c=HallTests.Make(f);Ok("Apex ISO layout has its two extra keys",c.Def.Keys.Count()==62&&c.MagBase.Find(0x64)>=0&&c.MagBase.Find(0x32)>=0&&c.MagBase.Find(0x31)<0);
  f=new SimApexKeys{Firm="@error"};c=HallTests.Make(f);Ok("Apex wrong identity gets no writes",c.Kb==null&&Reading(f));f=new SimApexKeys{On=false};c=HallTests.Make(f);Ok("Apex silent keyboard is not offered",c.Kb==null&&Writes(f)==0);
  // ---- TKL 2023 ----
  f=new SimApexKeys(0x1628);f.Levels[4]=new byte[]{224,219};c=HallTests.Make(f);Ok("Apex 2023 shows its values with its own list",c.Kb!=null&&HallTests.At(c,"A").Act==4000&&HallTests.At(c,"S").Act==1800);Ok("Apex 2023 is view only",c.Board.View&&!c.Trusted&&c.Board.Url=="https://steelseries.com/gg");
  c.Trust().Wait();c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=600;return t;});c.ApplySwitches().Wait();Ok("Apex 2023 is never written",Reading(f));
  bool held=false;try{c.Mag.Write(new SimBus{Keyboard=false,Mouse=false,Fake=f},f.Device,c.MagDraft,c.MagBase);}catch(Exception e){held=e.Message=="Command not allowed";}Ok("Apex 2023 writing is blocked in the sender too",held&&Reading(f));
  // ---- Mini ----
  f=new SimApexKeys(0x161E);f.Flash[784+13]=33;f.Flash[2000]=0xAB;f.Flash[1064+15]=3;f.Seal();c=HallTests.Make(f);Ok("Apex Mini is found and drawn",c.Kb!=null&&c.Def.Name=="SteelSeries Apex Pro Mini"&&c.Def.Keys.Count()==63);Ok("Apex Mini connecting only reads",Reading(f)&&f.Log.Count(l=>l.StartsWith("83-01-80-F4-01"))==23);
  Ok("Apex Mini levels become depths",HallTests.At(c,"S").Act==1700&&HallTests.At(c,"S").Down==200);Ok("Apex Mini asks the owner first",!c.Def.Safe&&!c.Trusted&&!c.Board.View);
  c.MarkAll(new[]{HallTests.Key(c,"S")});c.EditTune(t=>{t.Act=600;return t;});c.ApplySwitches().Wait();Ok("Apex Mini nothing is sent before that",Reading(f));c.ResetSwitches();c.Trust().Wait();c.ApplySwitches().Wait();Ok("Apex Mini no change writes nothing",Reading(f));
  var was=(byte[])f.Flash.Clone();f.Log.Clear();f.Sent.Clear();HallTests.Put(c,new[]{"S"},t=>{t.Act=3700;t.Rapid=true;t.Down=t.Up=100;return t;});
  var want=(byte[])was.Clone();want[784+30]=0xD1;want[854+30]=0xC9;want[1064+30]=2;want[1134+30]=1;uint sum=SimApexKeys.Check(want,11296);for(int i=0;i<4;i++)want[11296+i]=(byte)(sum>>8*i);
  Ok("Apex Mini changes four bytes and the checksum, nothing else",f.Flash.SequenceEqual(want));Ok("Apex Mini 3.7 mm has the levels of the captured profile",f.Flash[814]==0xD1&&f.Flash[884]==0xC9);
  var log=f.Log.Where(l=>!l.StartsWith("83-")&&!l.StartsWith("90-")).Select(l=>l.Substring(0,8)).ToList();Ok("Apex Mini erases, writes 23 pieces, closes and loads",log.Count==27&&log[0]=="02-01-80"&&log.Skip(1).Take(23).All(x=>x=="03-01-80")&&log[24]=="B1-00-00"&&log[25]=="B2-00-00"&&log[26]=="34-00-00"&&f.Bad.Count==0);
  Ok("Apex Mini piece has the documented head",f.Sent.Where(m=>m[1]==3).Skip(1).Take(1).All(m=>m.Length==513&&Hex(m,10)=="00-03-01-80-F4-01-F4-01-00-00"));Ok("Apex Mini result is read back",HallTests.At(c,"S").Act==3700&&HallTests.At(c,"S").Rapid&&!c.MagDirty);
  HallTests.Put(c,new[]{"Q"},t=>{t.Act=1000;return t;});HallTests.Put(c,new[]{"W"},t=>{t.Act=1000;return t;});Ok("Apex Mini keys sit at their own places",f.Flash[784+15]==57&&f.Flash[784+16]==57&&f.Flash[1064+15]==3);
  was=(byte[])f.Flash.Clone();f.Erased=0;f.Lose=7;HallTests.Put(c,new[]{"S"},t=>{t.Act=1000;return t;});Ok("Apex Mini lost piece: the old profile is put back",f.Flash.SequenceEqual(was)&&f.Erased==2&&c.Bad&&HallTests.At(c,"S").Act==3700);
  f.Fail=2;HallTests.Put(c,new[]{"S"},t=>{t.Act=1000;return t;});Ok("Apex Mini refused twice: the old profile is still put back",f.Flash.SequenceEqual(was)&&c.Bad);
  f.Silent=true;HallTests.Put(c,new[]{"S"},t=>{t.Act=1000;return t;});Ok("Apex Mini without acknowledgements the comparison decides",f.Flash[814]==57&&HallTests.At(c,"S").Act==1000);
  f=new SimApexKeys(0x161E);f.Flash[3000]^=1;c=HallTests.Make(f);Ok("Apex Mini wrong checksum is not touched",c.Kb==null&&Reading(f));f=new SimApexKeys(0x161E);f.Flash[780]=7;f.Seal();c=HallTests.Make(f);Ok("Apex Mini other profile version is not touched",c.Kb==null&&Reading(f));
  f=new SimApexKeys(0x161E);f.Flash[2499]=1;f.Seal();c=HallTests.Make(f);Ok("Apex Mini profile outside the checked shape is view only",c.Kb!=null&&c.Board.View&&Reading(f));
  // ---- others ----
  var e2=new SimApexKeys(0x1614);c=HallTests.Make(e2);Ok("Apex first generation is sent to the maker's page",c.Kb==null&&e2.Log.Count==0&&c.Items.Any(i=>i.Name=="SteelSeries Apex Pro TKL"&&i.Url=="https://steelseries.com/gg"));
  Ok("Apex leaves the bootloader, mice and other interfaces alone",new[]{new Device{Vendor=0x1038,Product=0x1643,Page=0xFFC0,Usage=1,Input=65,Output=65,Feature=645},new Device{Vendor=0x1038,Product=0x1642,Page=0xFFC1,Usage=1,Input=65},new Device{Vendor=0x1038,Product=0x183A,Page=0xFFC0,Usage=1,Input=65,Output=65}}.All(d=>!d.IsHall));
 }
}
