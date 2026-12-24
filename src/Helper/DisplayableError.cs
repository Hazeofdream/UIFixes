using System;
using System.Collections.Generic;
using EFT;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Injection;

namespace UIFixes;

// An inventory error with a text of our choice. There is only one instance per text, as the game never lets go of
// an instance of our own class, and some errors are created every frame while dragging.
public class DisplayableError : InventoryError
{
    private static readonly Dictionary<(string, string), DisplayableError> Errors = [];

    private string _text;
    private string _description;

    public DisplayableError(IntPtr pointer) : base(pointer) { }

    private DisplayableError(string text, string description) : base(ClassInjector.DerivedConstructorPointer<DisplayableError>())
    {
        ClassInjector.DerivedConstructorBody(this);
        _text = text;
        _description = description;
    }

    public static DisplayableError Get(string text, string description)
    {
        if (!Errors.TryGetValue((text, description), out DisplayableError error))
        {
            error = new DisplayableError(text, description);
            Errors[(text, description)] = error;
        }

        return error;
    }

    // The description is the localized text
    public static DisplayableError Localized(string key)
    {
        return Get(key, key.Localized());
    }

    public override string ToString()
    {
        return _text;
    }

    public override string GetLocalizedDescription()
    {
        return _description;
    }
}
