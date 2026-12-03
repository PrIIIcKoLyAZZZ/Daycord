-- DAYCORD — DC-51
-- Configurable duration format for Excel report presets.
--
-- Stable values:
-- 0 = HoursAndMinutes
-- 1 = DecimalHours
-- 2 = TextDuration
--
-- Existing presets retain the default duration format.

ALTER TABLE ReportPresets
    ADD COLUMN DurationFormat INTEGER NOT NULL DEFAULT 0
        CHECK (
            typeof(DurationFormat) = 'integer'
                AND DurationFormat IN (0, 1, 2)
            );