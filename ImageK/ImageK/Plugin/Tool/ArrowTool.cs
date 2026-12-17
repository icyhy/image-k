using System;
using System.Drawing;
using System.Windows.Forms;
using ImageK.Gui;

namespace ImageK.Plugin.Tool
{
    public class ArrowTool : PlugInTool
    {
        public override bool consumesEvents() => false;

        public override void mousePressed(ImagePlus imp, MouseEventArgs e)
        {
            if (imp == null) return;
            ImageCanvas ic = imp.getCanvas();
            if (ic == null) return;
            int sx = e.X;
            int sy = e.Y;
            int ox = ic.offScreenX(sx);
            int oy = ic.offScreenY(sy);
            Arrow arrow = new Arrow(ox, oy, imp);
            imp.setRoi(arrow);
        }

        public override string getToolName()
        {
            return "Arrow Tool";
        }

        public override string getToolIcon()
        {
            return "C037L1e96L9656L969aL569aL9696";
        }

        public override void showOptionsDialog()
        {
            GenericDialog gd = new GenericDialog("Arrow Tool");
            gd.addNumericField("Width:", Arrow.getDefaultWidth(), 1);
            gd.addNumericField("Size:", Arrow.getDefaultHeadSize(), 1);
            gd.addChoice("Style:", Arrow.styles, Arrow.styles[Arrow.getDefaultStyle()]);
            gd.addCheckbox("Double headed", Arrow.getDefaultDoubleHeaded());
            gd.addCheckbox("Outline", Arrow.getDefaultOutline());
            gd.showDialog();
            if (gd.wasCanceled())
                return;
            double width = gd.getNextNumber();
            double size = gd.getNextNumber();
            int style = gd.getNextChoiceIndex();
            bool doubleHeaded = gd.getNextBoolean();
            bool outline = gd.getNextBoolean();

            Arrow.setDefaultWidth(width);
            Arrow.setDefaultHeadSize(size);
            Arrow.setDefaultStyle(style);
            Arrow.setDefaultDoubleHeaded(doubleHeaded);
            Arrow.setDefaultOutline(outline);

            Prefs.set(Arrow.WIDTH_KEY, width);
            Prefs.set(Arrow.SIZE_KEY, size);
            Prefs.set(Arrow.STYLE_KEY, style);
            Prefs.set(Arrow.DOUBLE_HEADED_KEY, doubleHeaded);
            Prefs.set(Arrow.OUTLINE_KEY, outline);

            ImagePlus imp = WindowManager.getCurrentImage();
            if (imp != null && imp.getRoi() is Arrow arrow)
            {
                arrow.setStrokeWidth((float)Arrow.getDefaultWidth());
                arrow.setHeadSize(Arrow.getDefaultHeadSize());
                arrow.setStyle(Arrow.getDefaultStyle());
                arrow.setDoubleHeaded(Arrow.getDefaultDoubleHeaded());
                arrow.setOutline(Arrow.getDefaultOutline());
                imp.draw();
            }
        }
    }
}
