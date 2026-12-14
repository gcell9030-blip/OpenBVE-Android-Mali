#nullable enable
using LibRender2;
using OpenBveApi;
using OpenBveApi.FileSystem;
using OpenBveApi.Hosts;

namespace OpenBveAndroid
{
    public static partial class OpenBveEngineBridge
    {
        private partial class AndroidRenderer : BaseRenderer
        {
            public AndroidRenderer(HostInterface h, BaseOptions opts, FileSystem fs) : base(h, opts, fs)
            {
            }
        }
    }
}
