namespace WinVora
{
    internal enum SensorAvailability { Complete, NeedsElevation, DriverMissing, NotReported }

    internal static class SensorAvailabilityEvaluator
    {
        /// <summary>
        /// Warum fehlen Temperatur, Takt oder Leistung des Prozessors? Die Sensorbibliothek
        /// liest sie nur über den Treiber PawnIO. Ohne ihn helfen auch Administratorrechte nicht.
        /// </summary>
        public static SensorAvailability Evaluate(HardwareReadings readings, bool elevated, bool driverInstalled)
        {
            if (readings.CpuTemperature != null && readings.CpuClockMhz != null && readings.CpuPowerWatts != null)
                return SensorAvailability.Complete;
            if (!driverInstalled) return SensorAvailability.DriverMissing;
            return elevated ? SensorAvailability.NotReported : SensorAvailability.NeedsElevation;
        }
    }
}
