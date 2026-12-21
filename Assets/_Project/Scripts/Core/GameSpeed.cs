namespace FactoryTycoon.Core
{
    public enum GameSpeed
    {
        Paused = 0,
        Normal1x = 1,
        Fast2x = 2,
        Fast3x = 3,
        Fast4x = 4,
        Fast6x = 6,
        Fast8x = 8
    }

    public static class GameSpeedExtensions
    {
        private static readonly GameSpeed[] OrderedSpeeds =
        {
            GameSpeed.Paused,
            GameSpeed.Normal1x,
            GameSpeed.Fast2x,
            GameSpeed.Fast3x,
            GameSpeed.Fast4x,
            GameSpeed.Fast6x,
            GameSpeed.Fast8x
        };

        public static int ToMultiplier(this GameSpeed speed) => (int)speed;

        public static GameSpeed StepUp(this GameSpeed current)
        {
            for (int i = 0; i < OrderedSpeeds.Length - 1; i++)
            {
                if (OrderedSpeeds[i] == current)
                {
                    return OrderedSpeeds[i + 1];
                }
            }
            return GameSpeed.Fast8x;
        }

        public static GameSpeed StepDown(this GameSpeed current)
        {
            for (int i = 1; i < OrderedSpeeds.Length; i++)
            {
                if (OrderedSpeeds[i] == current)
                {
                    return OrderedSpeeds[i - 1];
                }
            }
            return GameSpeed.Paused;
        }
    }
}
