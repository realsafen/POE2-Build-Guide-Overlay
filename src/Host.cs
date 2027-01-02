using System;
using System.Collections.Generic;

namespace BuildGuide
{
    /// <summary>What the windows may ask for and order. App carries it out, so the windows never touch files, the log or the clipboard themselves. Everything runs on the window thread.</summary>
    interface IHost
    {
        Settings Set { get; }
        Guide Guide { get; }                           // null as long as there is no build or no character yet
        Character Me { get; }                          // null as long as nobody is known
        bool MeSure { get; }                           // false: it is only the last one played, the log hasn't named anybody yet
        IList<Character> Characters { get; }
        IList<Build> Builds { get; }
        string LogState { get; }                       // "" when all is well, otherwise what is wrong in one short sentence
        DateTime Now { get; }
        void UseBuild(string id);
        void RemoveBuild(string id);
        void UseCharacter(string name);
        void ForgetCharacter(string name);
        void LoadFromClipboard();                      // a Path of Building code (or link text) that was copied before
        Fetch Fetch { get; }                           // he has opened a build page in his browser and is to download the files there. Null: nothing of the kind
        void LoadFetched();                            // loads the files that were found
        void StopFetch();
        void OpenPage();                               // the same page once more
        void LoadFromFile();                           // opens a normal Windows file window
        void TypeStats();                              // opens a small normal window to type resistances, attributes and gold
        void ChooseLog();
        void ChoosePobFolder();
        void AskKey(string which);                     // "open", "lock", "done", "big", and "bag", "skills", "sheet", "tree" for the game's own keys: the next key pressed becomes that key. AskKey("") stops asking
        string AskingKey { get; }                      // which one is being asked for right now, or ""
        string GameFileState { get; }                  // the game's own .build file: "written 14:05" or what is wrong
        string PobState { get; }                       // "imported 12 minutes ago", "Zara.xml, 2 days ago" or "nothing yet"
        void WriteGameFile();
        void Browse(string link);                      // opens a page of pathofexile.com in the player's browser, after his click
        void Copy(string text, string said);           // puts it on the clipboard and says `said` in the overlay
        void SettingsChanged();                        // after any change in Set: saves, and applies lock, size and so on
        IList<Sight> Sights { get; }                   // what the program can see right now, in the order to be shown. Cheap enough for once a second
        Updater Updater { get; }                       // looks for a newer version of this program
        void PasteSource();                            // his click: takes the address for updates from the clipboard
        void Problem();                                // opens the small window "Report a problem"
        void Hide();
        void Quit();
    }
    /// <summary>One way in which the program learns something, for the page "What I see". Id: "log", "check", "talk", "look", "pob", "file", "save". State: plain words with the age. Hint: one sentence about what he can do and what he gets, "" when there is nothing to do.</summary>
    sealed class Sight { public string Id = "", Name = "", State = "", Hint = ""; public bool Good; }
}
