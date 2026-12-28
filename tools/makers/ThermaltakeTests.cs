using System;using System.Linq;using Hayen;
static class ThermaltakeTests{
 public static readonly Device[] Devices={new SimThermaltake().Device};
 public static void Run(Action<string,bool> Ok){
  ThermaltakeMouse.Pace=0;var x=new SimThermaltake();var c=MakerTests.Make(x);Ok("Iris: read, view only",c.Info.Name=="Tt eSPORTS Iris Optical RGB"&&c.Base.DPI==1000&&c.Base.Polling==1000&&c.Info.View);
  Ok("Iris: request bytes, nothing else sent",x.Log[0]=="0C:DF-0D-00-00-00"&&x.Log[1]=="0C:C4-0C-02-00-00"&&x.Log.All(l=>l.StartsWith("0C:DF-0D")||l.StartsWith("0C:C4-0C")));
  MakerTests.Put(c,p=>{p.DPI=1600;return p;});Ok("Iris: never written",x.Profiles[2][10]==10&&x.Log.All(l=>l.StartsWith("0C:DF-0D")||l.StartsWith("0C:C4-0C")));
  x=new SimThermaltake();x.Profiles[2][0]=0;x.Profiles[2][10]=50;c=MakerTests.Make(x);Ok("Iris: 2000 Hz, 5000 DPI",c.Base.Polling==2000&&c.Base.DPI==5000);x.Profiles[2][10]=1;c=MakerTests.Make(x);Ok("Iris: 100 DPI",c.Base.DPI==100);
  x=new SimThermaltake{Garbled=true};c=MakerTests.Make(x);Ok("Iris: wrong checksum not shown",c.Ms==null);x=new SimThermaltake{Active=7};c=MakerTests.Make(x);Ok("Iris: nonsense not shown",c.Ms==null&&c.Items[0].Url!=null);x=new SimThermaltake{On=false};c=MakerTests.Make(x);Ok("Iris: silent",c.Ms==null);
  x=new SimThermaltake();c=MakerTests.Make(x);Ok("Iris: snap and debounce shown, 3 stands for 10 ms",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"snap","debounce"})&&c.Base.Ask("snap",9)==1&&c.Base.Ask("debounce",0)==10&&c.Info.View);x.Profiles[2][4]=0;x.Profiles[2][2]=0x7F;c=MakerTests.Make(x);Ok("Iris: unknown debounce not offered, snap is the top bit alone",c.Info.Extras.Select(e=>e.Key).SequenceEqual(new[]{"snap"})&&c.Base.Ask("snap",9)==0);
 }
}
