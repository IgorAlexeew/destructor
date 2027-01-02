package ru.lucerna.destructor;

import org.junit.Test;

import static org.junit.Assert.*;

public final class SelfUpdateTest {
    @Test public void automaticRetriesWaitOneHourAndNeverOverrideASystemPrompt() {
        assertTrue(SelfUpdate.canAttempt("0.1.802", null, null, 0));
        assertFalse(SelfUpdate.canAttempt("0.1.802", null, "0.1.802", 3_599_999L));
        assertTrue(SelfUpdate.canAttempt("0.1.802", null, "0.1.802", 3_600_000L));
        assertFalse(SelfUpdate.canAttempt("0.1.802", "0.1.802", "0.1.802", 86_400_000L));
        assertTrue(SelfUpdate.canAttempt("0.1.803", "0.1.802", "0.1.802", 1));
    }
}
