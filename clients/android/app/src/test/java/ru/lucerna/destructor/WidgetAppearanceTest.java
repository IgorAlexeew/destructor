package ru.lucerna.destructor;

import org.junit.Test;
import static org.junit.Assert.*;

public final class WidgetAppearanceTest {
    @Test public void existingWidgetsKeepTheirOriginalMode() {
        assertEquals("light", WidgetAppearance.originalMode("frost"));
        assertEquals("dark", WidgetAppearance.originalMode("pine"));
        assertEquals("dark", WidgetAppearance.originalMode("night"));
    }

    @Test public void everyPaletteAcceptsBothModesAndEveryAccent() {
        for (String theme : "night frost pine coal stone ochre sea plum clay".split(" "))
            for (String mode : new String[]{"light", "dark"})
                for (String accent : "orange sand sage sky lilac rose silver".split(" "))
                    assertEquals(mode, new WidgetAppearance(theme, mode, true, 16, accent).mode());
        assertThrows(IllegalArgumentException.class, () -> new WidgetAppearance("night", "dusk", true, 16, "orange"));
        assertThrows(IllegalArgumentException.class, () -> new WidgetAppearance("coal", "light", true, 16, "invalid"));
    }
}
