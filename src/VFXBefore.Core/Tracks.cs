using System;
using System.IO;
using System.IO.Compression;

namespace VFXBefore.Core
{
    public struct CameraSample
    {
        public float X;
        public float Y;
        /// <summary>角度，单位为度。</summary>
        public float Rotation;
        public float Size;
    }

    public struct PlanetSample
    {
        public float X;
        public float Y;
        public float Scale;
        public byte R, G, B, A;
        public bool Visible;
    }

    /// <summary>逐帧轨迹。二进制排布后用 gzip 压缩，再以 base64 写进 yaml。</summary>
    public static class Tracks
    {
        public const int MaxFrames = 2000000;
        public const int MaxPlanets = 8;
        private const uint Magic = 0x4B544256; // "VBTK"
        private const byte Version = 1;
        private const byte CameraKind = 1;
        private const byte PlanetKind = 2;
        private const int CameraBytes = 16;
        private const int PlanetBytes = 17;

        public static string EncodeCamera(CameraSample[] frames)
        {
            return Encode(CameraKind, frames.Length, 1, w =>
            {
                foreach (CameraSample s in frames)
                {
                    w.Write(s.X); w.Write(s.Y); w.Write(s.Rotation); w.Write(s.Size);
                }
            });
        }

        /// <param name="frames">frames[帧][星球]，每帧星球数必须相同。</param>
        public static string EncodePlanets(PlanetSample[][] frames)
        {
            int planets = frames.Length == 0 ? 0 : frames[0].Length;
            if (planets < 1 || planets > MaxPlanets) throw new ArgumentException("星球数量超出范围");
            return Encode(PlanetKind, frames.Length, planets, w =>
            {
                foreach (PlanetSample[] frame in frames)
                {
                    if (frame.Length != planets) throw new ArgumentException("每帧星球数量必须一致");
                    foreach (PlanetSample s in frame)
                    {
                        w.Write(s.X); w.Write(s.Y); w.Write(s.Scale);
                        w.Write(s.R); w.Write(s.G); w.Write(s.B); w.Write(s.A);
                        w.Write((byte)(s.Visible ? 1 : 0));
                    }
                }
            });
        }

        public static CameraSample[] DecodeCamera(string data)
        {
            return Decode(data, CameraKind, CameraBytes, (r, frameCount, items) =>
            {
                var result = new CameraSample[frameCount];
                for (int i = 0; i < frameCount; i++)
                {
                    result[i] = new CameraSample
                    {
                        X = r.ReadSingle(), Y = r.ReadSingle(), Rotation = r.ReadSingle(), Size = r.ReadSingle()
                    };
                }
                return result;
            });
        }

        public static PlanetSample[][] DecodePlanets(string data)
        {
            return Decode(data, PlanetKind, PlanetBytes, (r, frameCount, items) =>
            {
                var result = new PlanetSample[frameCount][];
                for (int i = 0; i < frameCount; i++)
                {
                    result[i] = new PlanetSample[items];
                    for (int p = 0; p < items; p++)
                    {
                        result[i][p] = new PlanetSample
                        {
                            X = r.ReadSingle(), Y = r.ReadSingle(), Scale = r.ReadSingle(),
                            R = r.ReadByte(), G = r.ReadByte(), B = r.ReadByte(), A = r.ReadByte(),
                            Visible = r.ReadByte() != 0
                        };
                    }
                }
                return result;
            });
        }

        /// <summary>按帧号（可带小数）插值。超出范围时取首尾帧。</summary>
        public static CameraSample Sample(CameraSample[] frames, double frame)
        {
            Locate(frames.Length, frame, out int a, out int b, out float t);
            CameraSample x = frames[a], y = frames[b];
            float turn = ((y.Rotation - x.Rotation) % 360f + 540f) % 360f - 180f;
            return new CameraSample
            {
                X = Lerp(x.X, y.X, t),
                Y = Lerp(x.Y, y.Y, t),
                Rotation = x.Rotation + turn * t,
                Size = Lerp(x.Size, y.Size, t)
            };
        }

        public static void Locate(int count, double frame, out int a, out int b, out float t)
        {
            if (count <= 0) throw new ArgumentException("轨迹为空");
            if (double.IsNaN(frame) || frame < 0) frame = 0;
            if (frame > count - 1) frame = count - 1;
            a = (int)frame;
            b = Math.Min(a + 1, count - 1);
            t = (float)(frame - a);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static string Encode(byte kind, int frames, int items, Action<BinaryWriter> body)
        {
            if (frames < 1 || frames > MaxFrames) throw new ArgumentException("帧数超出范围");
            using (var buffer = new MemoryStream())
            {
                using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal, true))
                using (var writer = new BinaryWriter(gzip))
                {
                    writer.Write(Magic);
                    writer.Write(Version);
                    writer.Write(kind);
                    writer.Write(frames);
                    writer.Write((byte)items);
                    body(writer);
                }
                return Convert.ToBase64String(buffer.ToArray());
            }
        }

        private static T Decode<T>(string data, byte kind, int itemBytes, Func<BinaryReader, int, int, T> body)
        {
            try
            {
                using (var source = new MemoryStream(Convert.FromBase64String(data)))
                using (var gzip = new GZipStream(source, CompressionMode.Decompress))
                {
                    var header = new BinaryReader(new MemoryStream(ReadExactly(gzip, 11)));
                    if (header.ReadUInt32() != Magic || header.ReadByte() != Version || header.ReadByte() != kind)
                        throw new FormatException("轨迹数据类型或版本不对");
                    int frames = header.ReadInt32();
                    int items = header.ReadByte();
                    if (frames < 1 || frames > MaxFrames || items < 1 || items > MaxPlanets)
                        throw new FormatException("轨迹大小超出范围");

                    // 只解压头部声明的长度，避免异常数据耗尽内存
                    byte[] payload = ReadExactly(gzip, checked(frames * items * itemBytes));
                    if (gzip.ReadByte() >= 0) throw new FormatException("轨迹数据比声明的长");
                    return body(new BinaryReader(new MemoryStream(payload)), frames, items);
                }
            }
            catch (InvalidDataException e)
            {
                throw new FormatException("轨迹数据损坏", e);
            }
        }

        private static byte[] ReadExactly(Stream stream, int length)
        {
            var result = new byte[length];
            int done = 0;
            while (done < length)
            {
                int n = stream.Read(result, done, length - done);
                if (n <= 0) throw new FormatException("轨迹数据不完整");
                done += n;
            }
            return result;
        }
    }
}
