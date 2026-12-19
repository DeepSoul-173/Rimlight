using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Media;

namespace Rimlight
{
    // One capture session per selected window, regardless of the number of lit monitors.
    internal sealed class WindowFrames : IDisposable
    {
        [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ICaptureInterop
        {
            [PreserveSig] int CreateForWindow(IntPtr window,ref Guid iid,out IntPtr item);
        }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,IntPtr levels,
            uint count,uint version,out IntPtr device,out int feature,out IntPtr context);
        [DllImport("d3d11.dll")]
        static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr instance);

        internal static GraphicsCaptureItem Select(IntPtr handle)
        {
            if(!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException();
            var interop=(ICaptureInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
            var iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            IntPtr ptr;
            Marshal.ThrowExceptionForHR(interop.CreateForWindow(handle,ref iid,out ptr));
            try { return (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr); }
            finally { Marshal.Release(ptr); }
        }

        static IDirect3DDevice Device()
        {
            IntPtr device,context,dxgi=IntPtr.Zero,instance=IntPtr.Zero;
            int feature;
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,
                out device,out feature,out context));
            try
            {
                var iid=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device,ref iid,out dxgi));
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out instance));
                return (IDirect3DDevice)Marshal.GetObjectForIUnknown(instance);
            }
            finally
            {
                if(instance!=IntPtr.Zero) Marshal.Release(instance);
                if(dxgi!=IntPtr.Zero) Marshal.Release(dxgi);
                Marshal.Release(context); Marshal.Release(device);
            }
        }

        const DirectXPixelFormat Format=DirectXPixelFormat.B8G8R8A8UIntNormalized;
        IDirect3DDevice device;
        Direct3D11CaptureFramePool pool;
        GraphicsCaptureSession session;
        SizeInt32 size;
        VideoFrame small,source;
        Direct3D11CaptureFrame frame;
        IAsyncAction copy;
        readonly byte[] pixels=new byte[128*80*4];
        readonly Windows.Storage.Streams.Buffer buffer=new Windows.Storage.Streams.Buffer(128*80*4);
        readonly RectangleF crop;
        internal bool Ready,Resized;
        internal VideoRegion Video;
        bool saving, interval;
        int lastReach,lastVibrance;
        internal WindowFrames(GraphicsCaptureItem item, RectangleF crop,bool saver)
        {
            this.crop=crop;
            try
            {
                device=Device();
                size=item.Size;
                pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,Format,2,size);
                small=new VideoFrame(BitmapPixelFormat.Bgra8,128,80,BitmapAlphaMode.Premultiplied);
                session=pool.CreateCaptureSession(item);
                if(Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession","IsCursorCaptureEnabled"))
                    session.IsCursorCaptureEnabled=false;
                interval=Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession","MinUpdateInterval");
                Pace(saver);
                session.StartCapture();
            }
            catch { Dispose(); throw; }
        }

        void Pace(bool saver)
        {
            saving=saver;
            if(interval) session.MinUpdateInterval=TimeSpan.FromMilliseconds(saver ? 90 : 40);
        }

        internal static Rectangle Project(RectangleF crop,int width,int height)
        {
            int x=Math.Max(0,(int)Math.Round(crop.Left*width)),y=Math.Max(0,(int)Math.Round(crop.Top*height));
            int right=Math.Min(width,(int)Math.Round(crop.Right*width)),bottom=Math.Min(height,(int)Math.Round(crop.Bottom*height));
            if(right<=x || bottom<=y) throw new InvalidOperationException("Empty video region.");
            return Rectangle.FromLTRB(x,y,right,bottom);
        }

        // Poll the transfer without blocking the UI. Only a 128 x 80 BGRA grid enters managed memory.
        internal bool Read(ScreenColors colors,bool saver,double now)
        {
            if(saving!=saver) Pace(saver);
            bool changed=false;
            if(copy!=null)
            {
                if(copy.Status==AsyncStatus.Started) return false;
                copy.GetResults();
                small.SoftwareBitmap.CopyToBuffer(buffer);
                using(var reader=Windows.Storage.Streams.DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
                ReleaseFrame();
                Ready=true;
                changed=true;
            }
            if(Video!=null)
            {
                if(changed) Video.Observe(pixels,now);
                Ready=Video.Active(now);
            }
            // A paused player may supply no more frames. Finish smoothing the last grid
            // and immediately apply any changes to the region analysis.
            if(Ready && (changed || colors.Change>2 || lastReach!=colors.Reach || lastVibrance!=colors.Vibrance))
            {
                lastReach=colors.Reach; lastVibrance=colors.Vibrance;
                colors.UpdatePixels(Video==null ? pixels : Video.Crop(pixels));
                changed=colors.Change>2;
            }
            frame=pool.TryGetNextFrame();
            if(frame==null) return changed;
            var content=frame.ContentSize;
            if(content.Width<2 || content.Height<2) { ReleaseFrame(); Ready=false; return false; }
            if(content.Width!=size.Width || content.Height!=size.Height)
            {
                ReleaseFrame();
                // Reopen so even a paused video produces an initial frame at its new size.
                Resized=true; Ready=false;
                return false;
            }
            var r=Project(crop,size.Width,size.Height);
            source=VideoFrame.CreateWithDirect3D11Surface(frame.Surface);
            copy=source.CopyToAsync(small,new BitmapBounds { X=(uint)r.X,Y=(uint)r.Y,Width=(uint)r.Width,Height=(uint)r.Height },
                new BitmapBounds {Width=128,Height=80});
            return changed;
        }

        void ReleaseFrame()
        {
            if(copy!=null){ copy.Close(); copy=null; }
            if(source!=null){ source.Dispose(); source=null; }
            if(frame!=null){ frame.Dispose(); frame=null; }
        }

        bool disposed;
        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            // The session can wait for outstanding surfaces on close. Return the
            // frame after its GPU copy completes, before disposing the session.
            if(copy!=null && copy.Status==AsyncStatus.Started)
            {
                copy.Completed=(op,status)=>Cleanup();
                return;
            }
            Cleanup();
        }
        void Cleanup()
        {
            ReleaseFrame();
            if(session!=null){ session.Dispose(); session=null; }
            if(pool!=null){pool.Dispose(); pool=null;}
            if(small!=null){small.Dispose(); small=null;}
            if(device!=null){device.Dispose(); device=null;}
        }
    }
}
