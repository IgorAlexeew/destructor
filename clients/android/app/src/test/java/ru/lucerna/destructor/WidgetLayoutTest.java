package ru.lucerna.destructor;

import org.junit.Test;

import static org.junit.Assert.*;

public final class WidgetLayoutTest {
    @Test public void resizingShowsWholeRowsInOrderWithoutGrowingPastTheLimit() {
        for (int width : new int[]{120, 148, 194, 195, 220, 260, 336, 600}) {
            for (float scale : new float[]{.85f, 1f, 1.3f, 1.6f, 2f}) {
                int previous = 1;
                for (int height = 116; height <= 980; height++) {
                    var layout = WidgetLayout.fit(width, height, scale, 100, 100, false);
                    assertTrue(layout.rows() >= previous && layout.rows() <= WidgetLayout.LIMIT);
                    assertTrue(layout.leadHeight() >= (layout.stacked() ? 90 : 52));
                    assertTrue(layout.rowHeight() >= 44 && layout.rowHeight() <= 64);
                    assertTrue(layout.surplus() >= 0);
                    assertEquals(height, WidgetLayout.CHROME + layout.leadHeight() + layout.surplus()
                            + (layout.rows() - 1) * layout.rowHeight());
                    assertTrue(layout.titleLines() >= 1 && layout.titleLines() <= 3);
                    previous = layout.rows();
                }
                assertEquals(WidgetLayout.LIMIT, previous);
            }
        }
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
