#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/8 14:21:10
 * 版本：V1.0.0
 * 描述：
 *
 * ----------------------------------------------------------------
 * 修改人：
 * 时间：
 * 修改说明：
 *
 * 版本：V1.0.1
 *----------------------------------------------------------------*/
#endregion << 版 本 注 释 >>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ImageK.Util
{
    public class PathUtil
    {
        public static string GetName(string path)
        {
            int i = path.LastIndexOf('/');
            if (i == -1)
                i = path.LastIndexOf('\\');
            if (i > 0)
                return path.Substring(i + 1);
            else
                return path;
        }

        public static string GetDir(string path)
        {
            int i = path.LastIndexOf('/');
            if (i == -1)
                i = path.LastIndexOf('\\');
            if (i > 0)
                return path.Substring(0, i + 1);
            else
                return "";
        }

        public static string AddSeparator(string path)
        {
            if (path == null)
                return null;
            var result = path;
            if (path.Length > 0 && !(path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith("/")))
            {
                if (IJ.IsWindows() && path.Contains(Path.DirectorySeparatorChar))
                    result += Path.DirectorySeparatorChar;
                else
                    result += "/";
            }
            return result;
        }
    }
}
