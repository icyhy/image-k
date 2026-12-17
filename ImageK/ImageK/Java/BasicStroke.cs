#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/23 9:49:27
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
    public class BasicStroke:Stroke
    {
        private readonly float width = 1.0f;

        public BasicStroke()
        {

        }

        public BasicStroke(float width)
        {
            this.width = width;
            // this(width, CAP_SQUARE, JOIN_MITER, 10.0f, null, 0.0f);
        }

        public float getLineWidth()
        {
            return width;
        }

        public Shape createStrokedShape(Shape p)
        {
            throw new NotImplementedException();
        }
    }
}
