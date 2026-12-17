using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ImageK.Java.Extensions
{
    public static class IntExtensions
    {
        public static string toHexString(this int i)
        {
            return i.ToString("X");
        }
    }
}
