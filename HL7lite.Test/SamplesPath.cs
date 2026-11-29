using System;
using System.IO;
using System.Reflection;

namespace HL7lite.Test
{
    public static class SamplesPath
    {
        public static string Value => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + "/";
    }
}
