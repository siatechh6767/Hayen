using System;using System.Linq;using Hayen;
static class AngryMiaoTests{
 public static readonly Device[] Devices={new SimAngryMiao().Device,new SimAngryMiao{Pid=0x402A}.Device,new SimAngryMiao{Pid=0x402C}.Device};
 static int Two(byte[] b,int i){return b[i]|b[i+1]<<8;}
 static bool Cell(Core c,int level,bool? on){return c.MsPower!=null&&c.MsPower.Percent==level&&c.MsPower.Charging==on;} static bool Bare(Core c){return c.Ms!=null&&c.MsPower==null&&c.Base.DPI==800;}
 public static void Run(Action<string,bool> Ok){
  AngryMiaoMouse.Pace=0;foreach(int pid in new[]{0x5007,0x402A,0x402C}){var x=new SimAngryMiao{Pid=pid};bool bt=pid==0x402C;string n="Angry Miao Infinity .100 "+pid.ToString("x")+": ";var c=MakerTests.Make(x);Ok(n+"read",c.Info.Name=="Angry Miao Infinity .100"&&c.Base.DPI==800&&c.Base.Polling==1000&&c.Base.LOD==1&&c.Base.Motion&&!c.Base.Hyper&&!c.Base.Snap&&!c.Info.Safe&&c.Info.Max==30000&&!x.Chosen&&c.Info.Rates.Length==(bt?1:7));
   Ok(n+"request bytes, reading only",x.Log.Contains("8F-00-00-00-00-00-00-70-00-00-00-00")&&x.Log.All(l=>l.StartsWith("F6")||l.StartsWith("8F")||l.StartsWith("D3")||l.StartsWith("D4")||l.StartsWith("D6")));
   Ok(n+"battery, request bytes",Cell(c,82,false)&&x.Log.Contains("D6-00-00-00-00-00-00-29-00-00-00-00"));x.Plug=1;x.Cell=40;c.ReadMouse().Wait();Ok(n+"battery charging",Cell(c,40,true));x.Plug=2;x.Cell=100;c.ReadMouse().Wait();Ok(n+"battery full",Cell(c,100,false));x.Plug=3;c.ReadMouse().Wait();Ok(n+"battery, unknown state",Cell(c,100,null));foreach(int bad in new[]{0,1}){var z=new SimAngryMiao{Pid=pid,Known=(byte)bad,Cell=(byte)(82+100*bad)};Ok(n+(bad==0?"battery not known":"nonsense battery is not shown, the rest is"),Bare(MakerTests.Make(z)));}
   var dpi=(byte[])x.Dpi.Clone();var opt=(byte[])x.Opt.Clone();
   MakerTests.Put(c,p=>{p.DPI=1600;if(!bt)p.Polling=8000;p.LOD=2;p.Motion=false;p.Hyper=true;p.Snap=true;return p;});Ok(n+"written",!c.Bad&&c.Base.DPI==1600&&Two(x.Dpi,10)==1600&&Two(x.Dpi,26)==1600&&x.Opt[52]==2&&x.Opt[63]==0&&x.Opt[12]==1&&x.Opt[53]==1&&x.Log.Contains("54-00-01-04-00-00-00-A6-90-01-40-06"));
   Ok(n+"click filter moves with the rate",bt?x.Opt[9]==1&&x.Opt[10]==4:x.Opt[9]==129&&x.Opt[10]==31&&x.Opt[61]==31&&x.Opt[62]==4);Ok(n+"the rest untouched",Enumerable.Range(8,56).All(i=>(x.Dpi[i]==dpi[i]||new[]{10,11,26,27}.Contains(i))&&(x.Opt[i]==opt[i]||new[]{9,10,12,52,53,61,62,63}.Contains(i))));
   foreach(int v in new[]{50,30000}){MakerTests.Put(c,p=>{p.DPI=v;return p;});Ok(n+"DPI "+v,!c.Bad&&c.Base.DPI==v);}if(!bt){bool all=true;foreach(int hz in new[]{125,250,500,2000,4000,1000}){MakerTests.Put(c,p=>{p.Polling=hz;return p;});all&=!c.Bad&&c.Base.Polling==hz;}Ok(n+"every rate, filter back where it was",all&&x.Opt[10]==4&&x.Opt[61]==4);}
   x.Deaf=true;MakerTests.Put(c,p=>{p.DPI=400;return p;});Ok(n+"ignored change reported",c.Bad&&c.Base.DPI==30000);}
  var y=new SimAngryMiao{On=false};var k=MakerTests.Make(y);Ok("Angry Miao: asleep behind its receiver, receiver let go",k.Ms==null&&k.Items[0].Asleep&&!y.Chosen);y.On=true;k.Poll().Wait();Ok("Angry Miao: wakes up",k.Ms!=null);
  k=MakerTests.Make(new SimAngryMiao{Id=2223});Ok("Angry Miao: unknown model left alone",k.Ms==null&&k.Items[0].Url!=null);y=new SimAngryMiao();y.Opt[9]=77;k=MakerTests.Make(y);Ok("Angry Miao: nonsense not shown",k.Ms==null&&k.Items[0].Url!=null);Ok("Angry Miao: another maker on the same number left alone",!AngryMiaoMakers.List[0].Owns(new SimAngryMiao{Usb="2.4G Wireless Receiver"}.Device));
 }
}
