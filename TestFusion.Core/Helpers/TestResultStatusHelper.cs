namespace TestFusion.Core.Helpers;

public static class TestResultStatusHelper {
    public static bool IsRedSelection(int color) => color is 1 or 2 or 3 or 4 or 7 or 8;
    public static bool IsGreenOrWorseSelection(int color) => IsRedSelection(color) || color == 6;
    public static bool UsesRedBackground(int color) => color is 1 or 2 or 3 or 4 or 8;
    public static bool IsBlue(int color) => color == 5;
    public static bool IsGreen(int color) => color == 6;
}
