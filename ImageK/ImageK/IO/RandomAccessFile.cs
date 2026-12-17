#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/8 17:35:09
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

namespace ImageK.IO
{
    public class RandomAccessFile
    {
        public void Close()
        {
            throw new NotImplementedException();
        }

        public void seek(long loc)
        {
            throw new NotImplementedException();
        }

        public long getFilePointer()
        {
            throw new NotImplementedException();
        }

        public int read(byte[] bytes, int off, int len)
        {
            throw new NotImplementedException();
        }
    }
}
