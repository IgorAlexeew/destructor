package ru.lucerna.destructor;

// All geometry is in dp. The launcher can supply different rectangles for each
// instance, orientation and folded state, irrespective of the grid cell count.
record WidgetLayout(int rows, int rowHeight, int leadHeight, int surplus, int gutter,
                    int titleSize, int titleLines, int rowLines, boolean label,
                    boolean mark, boolean arrow, boolean artwork, boolean stacked) {
    static final int ROW = 44;
    static final int CHROME = 64; // Header 44, outer insets 6 + 6, card margins 4 + 4.

    private static final int MIN_LEAD = 50;
    private static final int STACKED_LEAD = 90;

    // Reserve room for the first task. Then fit whole, independently tappable rows.
    private static int capacity(int height, int lead, int row) {
        return 1 + Math.max(0, height - CHROME - lead) / row;
    }

    static int maximumRows(int height) {
        return capacity(height, MIN_LEAD, ROW);
    }

    static WidgetLayout fit(int width, int height, float fontScale, int tasks, int count, boolean offline) {
        float scale = Math.max(1f, fontScale);
        int gutter = width < 220 ? 6 : 10;
        int available = Math.max(1, height - CHROME);
        boolean stacked = width < 195 && available >= STACKED_LEAD;
        int minLead = stacked ? STACKED_LEAD : MIN_LEAD;
        int minRow = Math.max(ROW, Math.round(28 * scale));
        int rows = Math.max(1, Math.min(tasks, capacity(height, minLead, minRow)));
        int rowHeight = minRow;
        if (rows > 1) {
            int maxRow = Math.min(64, (available - minLead) / (rows - 1));
            rowHeight = Math.max(minRow, Math.min(maxRow, (int) (available / (rows + .7))));
        }
        int remaining = available - (rows - 1) * rowHeight;
        int leadHeight = Math.min(remaining, rows == 1 ? 156 : 126);
        int size = width < 180 ? 14 : width < 235 ? 16 : width < 285 ? 18 : width < 430 ? 22 : 24;
        if (leadHeight < 68) size = Math.min(18, size);
        int space = leadHeight - (stacked ? 52 : 8);
        int lines = Math.max(1, Math.min(3, (int) (space / (size * scale * 1.15))));
        // A narrow widget needs wrapping most when the system text size is large.
        if (stacked) lines = Math.max(2, lines);
        int rowLines = width < 280 ? 2 : 1;

        int content = width - 2 * gutter - 44;
        int chip = (int) Math.ceil((offline ? 49 : count >= 100 ? 31 : 19) * scale) + 16;
        int withLabel = chip + 18 + (int) Math.ceil(72 * scale);
        boolean label = content >= withLabel;
        boolean mark = content >= (label ? withLabel : chip + 8) + 30;
        boolean arrow = label && mark && content >= withLabel + 50;
        return new WidgetLayout(rows, rowHeight, leadHeight, remaining - leadHeight, gutter,
                size, lines, rowLines, label, mark, arrow, width >= 195 && leadHeight >= MIN_LEAD, stacked);
    }
}
