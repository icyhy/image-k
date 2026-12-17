#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/28 17:31:33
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

namespace ImageK.Java
{
    public class DirectColorModel:ColorModel
    {
        public DirectColorModel(int bits,
            int rmask, int gmask, int bmask): this(bits, rmask, gmask, bmask, 0)
        {
            
        }

         public DirectColorModel(int bits, int rmask, int gmask,
             int bmask, int amask)
         {
            // todo:
            //  super(ColorSpace.getInstance(ColorSpace.CS_sRGB),
            //      bits, rmask, gmask, bmask, amask, false,
            //      amask == 0 ? Transparency.OPAQUE : Transparency.TRANSLUCENT,
            //      ColorModel.getDefaultTransferType(bits));
            //  setFields();
         }

    }
}
