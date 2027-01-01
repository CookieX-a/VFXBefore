using System.IO;
using System.Text;

namespace VFXBefore.Core
{
    public static class SafeFile
    {
        /// <summary>先写临时文件再替换，中途失败不会留下半个文件。</summary>
        public static void WriteAllText(string path, string text)
        {
            string part = path + ".part";
            File.WriteAllText(part, text, new UTF8Encoding(false));
            Commit(part, path);
        }

        public static void Commit(string partPath, string finalPath)
        {
            if (File.Exists(finalPath)) File.Replace(partPath, finalPath, null);
            else File.Move(partPath, finalPath);
        }
    }
}
