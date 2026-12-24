using System;

namespace Hayen
{
    /// <summary>What a mouse says about its battery. Charging is null when it does not say.</summary>
    public class Power
    {
        public int Percent; public bool? Charging;
        /// <summary>Null for anything that is not a believable level, so that no made-up number is ever shown. A mouse that answers is not at 0.</summary>
        public static Power Of(int percent, bool? charging = null) { return percent < 1 || percent > 100 ? null : new Power { Percent = percent, Charging = charging }; }
        public bool Same(Power p) { return p != null && p.Percent == Percent && p.Charging == Charging; }
        /// <summary>Asks an open and prepared session. The battery is an extra: when it cannot be read, everything else goes on as before.</summary>
        public static Power Ask(object session) { var s = session as IPowered; if (s == null) return null; try { return s.Battery(); } catch { return null; } }
    }

    /// <summary>A session that can read the battery. Called after Prepare; it may only read, and returns null for a mouse without a battery.</summary>
    public interface IPowered { Power Battery(); }
}
