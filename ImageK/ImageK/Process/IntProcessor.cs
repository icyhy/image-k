#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/9 16:30:30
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

namespace ImageK.Process
{
    public class IntProcessor:ColorProcessor
    {

        /**Creates an IntProcessor from a pixel array. */
        public IntProcessor(int width, int height, int[] pixels): base(width, height, pixels)
        {
            
            makeDefaultColorModel();
        }

        public IntProcessor(int width, int height):base(width,height, new int[width*height])
        {
            //todo:
            //this(width, height, new int[width * height]);
        }
    }
}
