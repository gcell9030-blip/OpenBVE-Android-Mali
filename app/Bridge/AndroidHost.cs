#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenBveApi.Hosts;
using OpenBveApi.Objects;
using OpenBveApi.Sounds;
using OpenBveApi.Textures;

namespace OpenBveAndroid
{
    public static partial class OpenBveEngineBridge
    {
        private partial class AndroidHost : HostInterface
        {
            private readonly List<TextureInterface> _textures;
            private readonly List<ObjectInterface> _objects;
            private readonly List<SoundInterface> _sounds;
            public AndroidRenderer? Renderer;

            public AndroidHost(List<TextureInterface> textures, List<ObjectInterface> objects, List<SoundInterface> sounds)
                : base((HostApplication)0)
            {
                AndroidFallbackHost = this;
                _textures = textures;
                _objects = objects;
                _sounds = sounds;
            }

            public static string ResolvePath(string path)
            {
                if (string.IsNullOrEmpty(path)) return path;
                string normalized = path.Replace('\\', '/');
                if (File.Exists(normalized) || Directory.Exists(normalized)) return normalized;

                try
                {
                    string[] parts = normalized.Split('/', System.StringSplitOptions.RemoveEmptyEntries);
                    string current = normalized.StartsWith('/') ? "/" : "";
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string seg = parts[i];
                        string next = Path.Combine(current, seg);
                        if (File.Exists(next) || Directory.Exists(next))
                        {
                            current = next;
                            continue;
                        }
                        if (Directory.Exists(current))
                        {
                            string? match = Directory.EnumerateFileSystemEntries(current)
                                .FirstOrDefault(e => string.Equals(Path.GetFileName(e), seg, System.StringComparison.OrdinalIgnoreCase));
                            if (match != null)
                            {
                                current = match;
                                continue;
                            }
                        }
                        return normalized;
                    }
                    return current;
                }
                catch
                {
                    return normalized;
                }
            }

            public override bool LoadTexture(ref global::OpenBveApi.Textures.Texture Texture, OpenGlTextureWrapMode WrapMode)
            {
                return Renderer?.TextureManager != null &&
                       Renderer.TextureManager.LoadTexture(ref Texture, WrapMode, 0, default, 0);
            }

            public override bool LoadTexture(string Path, TextureParameters Parameters, out global::OpenBveApi.Textures.Texture Texture)
            {
                Texture = null!;
                if (string.IsNullOrWhiteSpace(Path)) return false;
                string resolved = ResolvePath(Path);

                if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved) &&
                    !resolved.EndsWith(".dds", System.StringComparison.OrdinalIgnoreCase))
                {
                    var nativeTex = DecodeTextureNative(resolved);
                    if (nativeTex != null)
                    {
                        Texture = Parameters != null ? nativeTex.ApplyParameters(Parameters) : nativeTex;
                        return true;
                    }
                }

                foreach (var p in _textures)
                {
                    if (p.CanLoadTexture(resolved) && p.LoadTexture(resolved, out Texture))
                    {
                        if (Parameters != null && Texture != null)
                            Texture = Texture.ApplyParameters(Parameters);
                        return true;
                    }
                }
                return false;
            }

            public override bool LoadObject(string Path, Encoding Encoding, out UnifiedObject Object)
            {
                Object = null!;
                if (string.IsNullOrWhiteSpace(Path)) return false;
                Encoding ??= Encoding.UTF8;
                string resolved = ResolvePath(Path);
                foreach (var p in _objects)
                {
                    if (p.CanLoadObject(resolved) && p.LoadObject(resolved, Encoding, out Object))
                        return true;
                }
                return false;
            }

            public override bool LoadSound(string Path, out global::OpenBveApi.Sounds.Sound Sound)
            {
                Sound = null!;
                if (string.IsNullOrWhiteSpace(Path)) return false;
                string resolved = ResolvePath(Path);
                foreach (var p in _sounds)
                {
                    if (p.CanLoadSound(resolved) && p.LoadSound(resolved, out Sound))
                        return true;
                }
                return false;
            }
        }
    }
}
