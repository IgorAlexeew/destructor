package ru.lucerna.destructor;

import org.junit.Test;

import static org.junit.Assert.*;

public final class WidgetLayoutTest {
    @Test public void resizingFitsAllWholeRowsWithoutShrinkingTapTargets() {
        for (int width : new int[]{120, 148, 194, 195, 220, 260, 336, 600}) {
            for (float scale : new float[]{.85f, 1f, 1.3f, 1.6f, 2f}) {
                int previous = 1;
                for (int height = 116; height <= 1400; height++) {
                    var layout = WidgetLayout.fit(width, height, scale, 100, 100, false);
                    int lead = layout.stacked() ? 90 : 50;
                    int row = Math.max(44, Math.round(28 * scale));
                    assertTrue(layout.rows() >= previous && layout.rows() <= WidgetLayout.maximumRows(height));
                    assertTrue(layout.leadHeight() >= lead);
                    // The next full task would require more height than the host allows.
                    assertTrue(WidgetLayout.CHROME + lead + layout.rows() * row > height);
                    assertTrue(layout.rowHeight() >= 44 && layout.rowHeight() <= 64);
                    assertTrue(layout.surplus() >= 0);
                    assertEquals(height, WidgetLayout.CHROME + layout.leadHeight() + layout.surplus()
                            + (layout.rows() - 1) * layout.rowHeight());
                    assertTrue(layout.titleLines() >= 1 && layout.titleLines() <= 3);
                    previous = layout.rows();
                }
                assertTrue(previous > 12);
            }
        }
    }

    @Test public void usesExtraRoomOnShortAndFullHeightWidgets() {
        assertEquals(3, WidgetLayout.fit(350, 245, 1, 25, 25, false).rows());
        assertEquals(4, WidgetLayout.fit(350, 246, 1, 25, 25, false).rows());
        assertEquals(6, WidgetLayout.fit(350, 350, 1, 25, 25, false).rows());
        assertEquals(12, WidgetLayout.fit(350, 641, 1, 25, 25, false).rows());
        assertEquals(13, WidgetLayout.fit(350, 642, 1, 25, 25, false).rows());
        assertEquals(16, WidgetLayout.fit(350, 800, 1, 25, 25, false).rows());
        assertEquals(3, WidgetLayout.fit(350, 800, 1, 3, 3, false).rows());
        assertEquals(30, WidgetLayout.maximumRows(1400));
    }

    @Test public void adaptsToShapeAndAvailableTasks() {
        var shortWide = WidgetLayout.fit(350, 166, 1, 5, 5, false);
        assertEquals(2, shortWide.rows());
        assertTrue(shortWide.artwork() && shortWide.label() && shortWide.arrow());
        var narrow = WidgetLayout.fit(148, 246, 1, 5, 5, false);
        assertEquals(3, narrow.rows());
        assertTrue(narrow.stacked() && !narrow.label() && !narrow.arrow());
        assertTrue(narrow.titleLines() >= 2);
        var largerText = WidgetLayout.fit(140, 246, 1.5f, 3, 3, false);
        assertEquals(2, largerText.titleLines());
        assertEquals(2, largerText.rowLines());
        var offline = WidgetLayout.fit(120, 116, 2, 1, 1, true);
        assertFalse(offline.mark() || offline.label() || offline.arrow());
        var three = WidgetLayout.fit(320, 392, 1, 3, 3, false);
        assertEquals(3, three.rows());
        assertTrue(three.surplus() > 0);
        // A short offline snapshot can have fewer items than the server's total.
        assertEquals(2, WidgetLayout.fit(320, 800, 1, 2, 30, true).rows());
        assertEquals(1, WidgetLayout.fit(320, 800, 1, 0, 0, false).rows());
    }
}
