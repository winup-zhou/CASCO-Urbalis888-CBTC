using System;
using System.IO;
using System.Linq;
using SlimDX.Direct3D9;

// Direct3D 9 asset check with BVE 6's own SlimDX, independent of the simulator.
class MeshCheck
{
    static int Main(string[] args)
    {
        try { Check(args[0]); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    static void Check(string folder)
    {
        var pp = new PresentParameters { Windowed = true, SwapEffect = SwapEffect.Discard,
            BackBufferWidth = 256, BackBufferHeight = 128, BackBufferFormat = Format.X8R8G8B8 };
        using (var window = new System.Windows.Forms.Form())
        using (var d3d = new Direct3D())
        using (var device = new Device(d3d, 0, DeviceType.Hardware, window.Handle,
            CreateFlags.SoftwareVertexProcessing, pp))
        using (var model = Mesh.FromFile(device, Path.Combine(folder, "TDT.x"), MeshFlags.SystemMemory))
        using (var screen = Texture.FromFile(device,Path.Combine(folder, "TDT.png")))
        {
            var materials = model.GetMaterials();
            var textures = materials.Select(x => x.TextureFileName).Where(x => !String.IsNullOrEmpty(x)).ToArray();
            var desc = screen.GetLevelDescription(0);
            Console.WriteLine("Faces {0}, materials {1}, textures {2}, size {3}x{4} {5}",
                model.FaceCount, materials.Length, String.Join(",",textures),desc.Width,desc.Height,desc.Format);
            if (model.FaceCount < 1000 || textures.Length!=1 || textures[0]!="TDT.png" ||
                desc.Format!=Format.A8R8G8B8 || desc.Width!=512 || desc.Height!=256) throw new Exception("Unexpected model");
        }
    }
}
