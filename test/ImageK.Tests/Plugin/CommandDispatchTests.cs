using ImageK;

namespace ImageK.Tests.Plugin;

internal static class CommandDispatchTests
{
    [TestCase("Unknown commands are reported through IJ error state")]
    public static void UnknownCommandReportsError()
    {
        new Menus(null).addMenuBar();
        IJ.redirectErrorMessages();

        new Executer("Definitely Unknown Command", null);

        TestAssert.Equal("Unrecognized command: \"Definitely Unknown Command\"", IJ.getErrorMessage());
    }

    [TestCase("Registered commands report missing plugin classes")]
    public static void RegisteredCommandWithMissingPluginReportsError()
    {
        new Menus(null).addMenuBar();
        Menus.getCommands()["Missing Plugin Command"] = "ImageK.Plugin.Does_Not_Exist";
        IJ.redirectErrorMessages();

        new Executer("Missing Plugin Command", null);

        var message = IJ.getErrorMessage();
        TestAssert.True(message != null && message.Contains("Plugin or class not found: \"ImageK.Plugin.Does_Not_Exist\""),
            $"Unexpected error message: {message}");
    }
}
