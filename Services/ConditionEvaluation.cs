namespace DiskSpaceTracker.Services;

/// <summary>How the ticked conditions of a trigger combine, apart from the engine so that it can be tested alone.</summary>
public static class ConditionEvaluation
{
    /// <summary>
    /// All (and) or Any (or) of the conditions, read in order and no further than needed: the first false
    /// settles All, the first true settles Any. No condition at all is met; one that throws is false.
    /// </summary>
    public static bool AreMet(bool all, IReadOnlyList<Func<bool>> conditions)
    {
        foreach (var condition in conditions)
        {
            bool result;
            try { result = condition(); }
            catch { result = false; }
            if (result != all) return result;
        }
        return all || conditions.Count == 0;
    }
}
