namespace HeroesOfDragonland.Combat
{
    // One edge, measured on the simulation clock. Never advances a legal action
    // window. The caller must still check life, equipment, stamina and crowd control.
    internal struct CombatInputWindow
    {
        internal const float Lead = .12f;
        private float remaining;
        internal bool Pending { get { return remaining > 0; } }
        internal void Clear() { remaining = 0; }

        internal bool Tick(bool pressed, float wait, float step)
        {
            if (!(wait >= 0 && wait <= Lead)) { Clear(); return false; }
            if (pressed) remaining = Lead;
            else if (Pending)
            {
                // A fixed step can cross both the unlock and the buffer deadline.
                // Accept the first legal tick, but never replay across a long stall.
                if (wait > 0 || step > .05f) remaining -= step;
            }
            if (wait > 0 || !Pending) return false;
            Clear();
            return true;
        }
    }
}
