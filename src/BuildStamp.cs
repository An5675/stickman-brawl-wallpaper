namespace StickBrawl
{
    // Riscritto da compila.bat a ogni compilazione: serve a sapere quale build sta girando
    // (compare nel log in %TEMP%\stickbrawl.log).
    static class BuildStamp
    {
        public const string Value = "non compilato da compila.bat";
    }
}
