using System;
using System.Collections;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;

// Standalone .NET Framework 4.8 smoke test. No BVE window or GPU required.
class Smoke
{
    const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    static Type plugin, panel, gdi;
    static object map;
    static int checks;
    static void Assert(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        checks++;
    }
    static void Set(string key, object value)
    {
        plugin.GetProperty(key).SetValue(map, value, null);
    }
    static void Tick(int ms, string expected)
    {
        Set("CurrentTime", TimeSpan.FromMilliseconds(ms));
        plugin.GetMethod("UpdateTdt", PrivateInstance).Invoke(map, null);
        var actual = (string)plugin.GetProperty("TdtText").GetValue(map, null);
        Assert(actual == expected, ms + " expected [" + expected + "] got [" + actual + "]");
    }
    static string Format(string raw)
    {
        return (string)panel.GetMethod("Format").Invoke(null, new object[] {raw});
    }
    static void Frame(string raw, bool red, string output, int width)
    {
        using (var helper = (IDisposable)Activator.CreateInstance(gdi, width, width/2))
        {
            var bmp = (Bitmap)gdi.GetField("Bitmap").GetValue(helper);
            var graphics = (Graphics)gdi.GetField("Graphics").GetValue(helper);
            panel.GetMethod("Draw").Invoke(null, new object[] {graphics,width,width/2,Format(raw),red});
            int scale = width == 512 ? 256 : width;
            int ox = (width-scale)/2, oy = ox/2;
            if (width==512)
            {
                Assert(bmp.GetPixel(0,0).A==0, "margin must be transparent");
                int cx = raw=="033" ? 340 : 256;
                var edge = bmp.GetPixel(cx,48);
                Assert(raw=="" ? edge.A==0 : edge.A>10 && edge.A<160, "spill alpha " + raw);
                if (raw!="") Assert((edge.R>edge.G)==(raw=="H" || red), "spill color " + raw);
                Assert(bmp.GetPixel(128,64).A==255, "opaque screen");
            }
            int lit = 0, wrong = 0, left = 64, right = -1;
            for (int y=0; y<32; ++y)
            for (int x=0; x<64; ++x)
            {
                var p = bmp.GetPixel(ox+(2*x+1)*scale/128, oy+(2*y+1)*scale/128);
                if (Math.Max(p.R,p.G) < 160) continue;
                if ((p.R > p.G) != (raw == "H" || red)) wrong++;
                left = Math.Min(left,x); right = Math.Max(right,x); lit++;
            }
            Assert(wrong==0, "color " + raw);
            Assert(lit==(raw=="" ? 0 : raw=="H" ? 332 : raw=="033" ? 898 : 984), "pixel count " + raw);
            if (raw=="033") Assert(left==2 && right==61, "three-digit alignment");
            if (raw=="H") Assert(left>=23 && right<=40, "H must be centered");
            if (width==512) {
                bmp.Save(output+"_spill.png",ImageFormat.Png);
                using(var face=bmp.Clone(new Rectangle(ox,oy,scale,scale/2),PixelFormat.Format32bppArgb))
                    face.Save(output+".png",ImageFormat.Png);
            }
        }
    }

    static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    static void Run(string[] args)
    {
        // Run in a disposable process with a synthetic station.
        string folder = Path.GetFullPath(args[0]);
        string[] roots = {folder, args[1], args[2], Path.Combine(args[2],"Extensions")};
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs a) {
            string name = new AssemblyName(a.Name).Name;
            foreach (var root in roots) {
                string path = Path.Combine(root, name + (name=="BveTs" ? ".exe" : ".dll"));
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        gdi = Assembly.LoadFrom(Path.Combine(args[2],"Extensions","DXDynamicTexture.dll"))
            .GetType("Zbx1425.DXDynamicTexture.GDIHelper",true);
        Assembly dll = Assembly.LoadFrom(Path.Combine(folder,"CASCO_Urbalis888_Map.dll"));
        plugin = dll.GetType("Urbalis888.Map.UrbalisMapPlugin",true);
        panel = dll.GetType("Urbalis888.Map.BerTdtPanel",true);
        // Exercise the real private tick without binding a simulator, patching signals or opening a cab.
        map = FormatterServices.GetUninitializedObject(plugin);
        var settings = dll.GetType("Urbalis888.Map.WaysideSettings",true);
        var stations = (IList)settings.GetField("Stations").GetValue(null);
        var t = dll.GetType("Urbalis888.Map.WaysideStation", true);
        var s = Activator.CreateInstance(t);
        t.GetField("Id").SetValue(s, 1);
        int dep = 10*3600000;
        stations.Clear(); stations.Add(s);
        Assert(stations.Count == 1, "Synthetic station missing");
        t.GetField("Location").SetValue(s, 0d);
        t.GetField("StopPosition").SetValue(s, 0d);
        t.GetField("Pass").SetValue(s, false);
        t.GetField("DepartureTime").SetValue(s, dep);
        t.GetField("RouteOpenTime").SetValue(s, dep-33000);
        Tick(dep-60000,"");
        Set("OBCULevel",2); // CBTC physical station: TDT lights when doors open
        Set("DoorOpen",true);
        Tick(dep-33001,"H");
        Tick(dep-33000,"033");
        Set("DoorOpen",false);
        Tick(dep-1,"001"); Tick(dep,"000"); Tick(dep+999,"000");
        Tick(dep+1000,"001"); Tick(dep+1234567,"999");
        t.GetField("RouteOpenTime").SetValue(s, 0);
        Tick(dep-1234567,"999");
        t.GetField("DepartureTime").SetValue(s, 2000);
        Tick(86399000,"003"); Tick(3000,"001");
        t.GetField("DepartureTime").SetValue(s, 0);
        Tick(4000,"");
        t.GetField("DepartureTime").SetValue(s, dep);
        Tick(dep-1000,"001");
        // Host-less fallback has no section list. Supply a stand-in exit position.
        plugin.GetField("tdtDepartureSignalLocation", PrivateInstance).SetValue(map,25d);
        Set("SelfTrainLocation",25d); Tick(dep,"000");
        Set("SelfTrainLocation",25.01d); Tick(dep+1000,"");
        Assert(!(bool)plugin.GetProperty("TdtVisible").GetValue(map,null),"still visible after exit");
        t.GetField("Pass").SetValue(s,true);
        Set("SelfTrainLocation",0d); Set("DoorOpen",true);
        Set("OBCULevel",2); Set("Localised",true); Set("RadioEquipped",true);
        Tick(dep-3000,"");
        Assert(Format("000")=="000" && Format("033")=="033" && Format("001")=="001", "padding");
        Assert(Format(null)=="" && Format("abc")=="" && Format("1234")=="", "unexpected input");
        for (int n=1; n<=999; n++) Assert(Format(n.ToString("D3"))==n.ToString("D3"), "format");
        foreach (int size in new int[]{64,256,512}) {
            Frame("",false,"off",size); Frame("H",false,"hold",size);
            Frame("033",false,"before",size); Frame("000",false,"zero",size);
            Frame("033",true,"after",size);
        }
        Console.WriteLine("PASS " + checks + " assertions / " + dll.FullName);
    }
}
