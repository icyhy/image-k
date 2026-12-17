#region << 版 本 注 释 >>
/*----------------------------------------------------------------
 * 版权所有 (c) 2022 北京超维景生物科技有限公司 保留所有权利。
 * CLR版本：4.0.30319.42000
 * 文件名：Kernel
 * 
 * 创建者：huangyang
 * 电子邮箱：huangyang@tvscope.cn
 * 创建时间：2023/2/15 14:42:13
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

namespace ImageK.Plugin.Filter
{
    /** ImageJ plugins that process an image may implement this interface.
    *  In addition to the features of PlugInFilter, it is better suited
    *  for filters that have a dialog asking for the options or filter
    *  parameters. It also offers support for preview, for a smooth
    *  progress bar when processing stacks and for calling back
    *  the PlugInFilterRunner (needed, e.g., to get the slice number
    *  when processing a stack in parallel threads).
     */
    public interface ExtendedPlugInFilter:PlugInFilter
    {
        /**
         * This method is called after <code>setup(arg, imp)</code> unless the
         * <code>DONE</code> flag has been set.
         * @param imp The active image already passed in the
         * <code>setup(arg, imp)</code> call. It will be null, however, if
         * the <code>NO_IMAGE_REQUIRED</code> flag has been set.
         * @param command The command that has led to the invocation of
         * the plugin-filter. Useful as a title for the dialog.
         * @param pfr The PlugInFilterRunner calling this plugin-filter.
         * It can be passed to a GenericDialog by <code>addPreviewCheckbox</code>
         * to enable preview by calling the <code>run(ip)</code> method of this
         * plugin-filter. <code>pfr</code> can be also used later for calling back
         * the PlugInFilterRunner, e.g., to obtain the slice number
         * currently processed by <code>run(ip)</code>.
         * @return  The method should return a combination (bitwise OR)
         * of the flags specified in interfaces <code>PlugInFilter</code> and
         * <code>ExtendedPlugInFilter</code>.
         */
        public int showDialog(ImagePlus imp, string command, PlugInFilterRunner pfr);

        /**
         * This method is called by ImageJ to inform the plugin-filter
         * about the passes to its run method. During preview, the number of
         * passes is one (or 3 for RGB images, if <code>CONVERT_TO_FLOAT</code>
         * has been specified). When processing a stack, it is the number
         * of slices to be processed (minus one, if one slice has been
         * processed for preview before), and again, 3 times that number
         * for RGB images processed with <code>CONVERT_TO_FLOAT</code>.
         */
        public void setNPasses(int nPasses);


        public static class Constants
        {
            /** Set this flag if the last preview image may be kept as a result.
                For stacks, this flag can lead to out-of-sequence processing of the
                slices, irrespective of the <code>PARALLELIZE_STACKS<code> flag.
             */
            public static int KEEP_PREVIEW = 0x1000000;
        }
    }


}
