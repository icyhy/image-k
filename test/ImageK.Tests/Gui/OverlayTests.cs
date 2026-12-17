using ImageK.Gui;

namespace ImageK.Tests.Gui;

internal static class OverlayTests
{
    [TestCase("Overlay add size get and remove preserve ImageJ collection semantics")]
    public static void AddSizeGetAndRemovePreserveImageJCollectionSemantics()
    {
        var overlay = new Overlay();
        var first = new Roi(1, 2, 3, 4);
        var second = new Roi(5, 6, 7, 8);

        overlay.add(first);
        overlay.add(null!);
        overlay.add(second);

        TestAssert.Equal(2, overlay.size());
        TestAssert.True(ReferenceEquals(first, overlay.get(0)));
        TestAssert.True(ReferenceEquals(second, overlay.get(1)));
        TestAssert.Equal<Roi?>(null, overlay.get(-1));
        TestAssert.Equal<Roi?>(null, overlay.get(2));

        overlay.remove(0);

        TestAssert.Equal(1, overlay.size());
        TestAssert.True(ReferenceEquals(second, overlay.get(0)));
    }

    [TestCase("Overlay clear and removeAll remove every Roi")]
    public static void ClearAndRemoveAllRemoveEveryRoi()
    {
        var overlay = new Overlay(new Roi(1, 2, 3, 4));
        overlay.add(new Roi(5, 6, 7, 8));

        overlay.clear();

        TestAssert.Equal(0, overlay.size());

        overlay.add(new Roi(9, 10, 11, 12));
        overlay.add(new Roi(13, 14, 15, 16));

        overlay.removeAll();

        TestAssert.Equal(0, overlay.size());
    }

    [TestCase("Overlay toArray returns a clone array")]
    public static void ToArrayReturnsCloneArray()
    {
        var overlay = new Overlay();
        var first = new Roi(1, 2, 3, 4);
        var second = new Roi(5, 6, 7, 8);
        overlay.add(first);
        overlay.add(second);

        var rois = overlay.toArray();
        rois[0] = new Roi(20, 21, 22, 23);

        TestAssert.Equal(2, rois.Length);
        TestAssert.Equal(2, overlay.size());
        TestAssert.True(ReferenceEquals(first, overlay.get(0)));
        TestAssert.True(ReferenceEquals(second, overlay.get(1)));
    }

    [TestCase("Overlay toArray with indexes follows requested index list")]
    public static void ToArrayWithIndexesFollowsRequestedIndexList()
    {
        var overlay = new Overlay();
        var first = new Roi(1, 2, 3, 4);
        var second = new Roi(5, 6, 7, 8);
        var third = new Roi(9, 10, 11, 12);
        overlay.add(first);
        overlay.add(second);
        overlay.add(third);

        var rois = overlay.toArray(new[] { 2, -1, 0, 99 });

        TestAssert.Equal(2, rois.Length);
        TestAssert.True(ReferenceEquals(third, rois[0]));
        TestAssert.True(ReferenceEquals(first, rois[1]));
    }

    [TestCase("Overlay duplicate clones overlay and Roi instances")]
    public static void DuplicateClonesOverlayAndRoiInstances()
    {
        var overlay = new Overlay();
        var roi = new Roi(1, 2, 3, 4);
        roi.setName("source");
        roi.setPosition(7);
        overlay.add(roi);
        overlay.drawLabels(true);
        overlay.drawNames(true);
        overlay.drawBackgrounds(true);
        overlay.selectable(false);
        overlay.setDraggable(false);

        var duplicate = overlay.duplicate();

        TestAssert.True(!ReferenceEquals(overlay, duplicate));
        TestAssert.Equal(1, duplicate.size());
        TestAssert.True(!ReferenceEquals(roi, duplicate.get(0)));
        TestAssert.Equal(roi.getBounds(), duplicate.get(0).getBounds());
        TestAssert.Equal("source", duplicate.get(0).getName());
        TestAssert.Equal(7, duplicate.get(0).getPosition());
        TestAssert.Equal(true, duplicate.getDrawLabels());
        TestAssert.Equal(true, duplicate.getDrawNames());
        TestAssert.Equal(true, duplicate.getDrawBackgrounds());
        TestAssert.Equal(false, duplicate.isSelectable());
        TestAssert.Equal(false, duplicate.isDraggable());
    }
}
