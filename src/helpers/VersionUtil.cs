namespace EverDriveUpdater.Helpers;

public static class VersionUtil
{
    /// <summary>Compares dotted numeric versions such as "3.11" and "26.1207". A leading "v" is ignored.</summary>
    public static int Compare(string a, string b)
    {
        int[] left = Parse(a);
        int[] right = Parse(b);

        for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            int l = i < left.Length ? left[i] : 0;
            int r = i < right.Length ? right[i] : 0;

            if (l != r)
            {
                return l.CompareTo(r);
            }
        }

        return 0;
    }

    public static bool Same(string a, string b)
    {
        return !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && Compare(a, b) == 0;
    }

    private static int[] Parse(string version)
    {
        return (version ?? string.Empty).Trim().TrimStart('v', 'V')
            .Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out int number) ? number : 0)
            .ToArray();
    }
}
