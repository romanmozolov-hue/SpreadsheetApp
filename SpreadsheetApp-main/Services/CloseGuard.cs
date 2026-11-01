namespace SpreadsheetApp.Services
{
    public static class CloseGuard
    {
        public static Func<Task<bool>>? Confirm { get; set; }

        public static bool AllowClose { get; set; }
    }
}
