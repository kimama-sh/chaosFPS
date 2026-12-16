namespace ChaosFPS.Networking
{
    public static class TwoPlayerTestSettings
    {
#if UNITY_EDITOR
        public static bool Enabled => true;
#else
        public static bool Enabled => false;
#endif
    }
}