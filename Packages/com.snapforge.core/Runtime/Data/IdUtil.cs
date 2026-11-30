using System;

namespace SnapForge
{
    public static class IdUtil
    {
        public static string New() => Guid.NewGuid().ToString("N");
    }
}
