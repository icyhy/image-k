#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/23 9:49:41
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
    public interface Stroke
    {
        /**
         * Returns an outline {@code Shape} which encloses the area that
         * should be painted when the {@code Shape} is stroked according
         * to the rules defined by the
         * object implementing the {@code Stroke} interface.
         * @param p a {@code Shape} to be stroked
         * @return the stroked outline {@code Shape}.
         */
        Shape createStrokedShape(Shape p);
    }
}
