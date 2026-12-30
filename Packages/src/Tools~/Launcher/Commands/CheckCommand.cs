namespace UniMutation.Launcher.Commands
{
    /// <summary>
    /// check: tells whether run would start with the same arguments, without launching anything or creating the output
    /// folder. The Editor window runs it before it closes the Editor.
    /// </summary>
    internal static class CheckCommand
    {
        public static int Execute(CommandContext context)
        {
            context.Require(context.Options.Target, "--target");
            context.Require(context.Options.Tests, "--tests");
            if (context.SessionExists())
            {
                return context.RefuseExistingSession();
            }

            context.EarlierReport();
            context.PrepareOutput(false);
            context.Out.WriteLine("uni-mutation: ready");
            return ExitCodes.Done;
        }
    }
}
