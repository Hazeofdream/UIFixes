using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.Runtime;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;
using UnityEngine.UI;

namespace UIFixes;

public static class Il2CppHelper
{
    // The same game object. == on two interface types only compares the wrappers, and there can be several for one object
    public static bool Same(this IIl2CppObjectBase left, IIl2CppObjectBase right)
    {
        return left is null || right is null ? left is null && right is null : left.Pointer == right.Pointer;
    }

    // UI.AddDisposable(() => ...) compiles, but picks the generic overload, which throws for managed delegates.
    public static void OnDispose(this CompositeDisposable disposable, Action action)
    {
        disposable.AddDisposable(Once(action));
    }

    // A delegate passed to the game is never freed, and neither is anything it captured. For one that only has to run
    // once, this lets go of the captures afterwards.
    public static Il2CppSystem.Action Once(Action action)
    {
        return new Action(() =>
        {
            Action once = action;
            action = null;
            once?.Invoke();
        });
    }

    // For a handler that belongs to one of our own objects. The delegate won't keep the object alive.
    public static Il2CppSystem.Action WeakAction<T>(this T instance, Action<T> action) where T : class
    {
        WeakReference<T> reference = new(instance);
        return new Action(() =>
        {
            if (reference.TryGetTarget(out T target))
            {
                action(target);
            }
        });
    }

    // For a button we added ourselves: when the UI element closes, the listener goes along with everything it captured
    public static void OnClick(this CompositeDisposable disposable, Button button, Action action)
    {
        button.onClick.AddListener(new Action(() => action?.Invoke()));
        disposable.OnDispose(() =>
        {
            button.onClick.RemoveAllListeners();
            button = null;
            action = null;
        });
    }

    // For handlers that live as long as the object they belong to: unsubscribe here, or let go of what they captured
    public static void OnDestroyed(this Component component, Action action)
    {
        component.GetOrAddComponent<DestroyListener>().Destroyed += action;
    }

    // The game's version of this only takes its own tasks
    public static async void HandleExceptions(this Task task)
    {
        try
        {
            await task;
        }
        catch (Exception ex)
        {
            Plugin.Instance.Logger.LogError(ex);
        }
    }

    // An instance of our own class and its IL2CPP half keep each other alive, along with every game object they
    // reference. Call this when the game is done with the instance, so both can be collected.
    public static void LetGo(this Il2CppObjectBase instance)
    {
        IntPtr pointer = instance.Pointer;
        GCHandle strongHandle = GCHandle.FromIntPtr(ClassInjectorBase.GetGcHandlePtrFromIl2CppObject(pointer));
        ClassInjector.AssignGcHandle(pointer, GCHandle.Alloc(instance, GCHandleType.Weak));
        strongHandle.Free();
    }

    // For game methods that take any enum
    public static Il2CppSystem.Enum ToIl2CppEnum<T>(this T value) where T : struct, Enum
    {
        return value.BoxIl2Cpp().Cast<Il2CppSystem.Enum>();
    }

    public static T GetOrAddComponent<T>(this GameObject gameObject) where T : Component
    {
        T component = gameObject.GetComponent<T>();
        return component != null ? component : gameObject.AddComponent<T>();
    }

    public static T GetOrAddComponent<T>(this Component component) where T : Component
    {
        return component.gameObject.GetOrAddComponent<T>();
    }

    public static IEnumerable<T> Flatten<T>(this IEnumerable<T> source, Func<T, IEnumerable<T>> getChildren)
    {
        T[] items = source.ToArray();
        return items.Concat(items.SelectMany(item => getChildren(item).Flatten(getChildren)));
    }
}

public class DestroyListener(IntPtr pointer) : MonoBehaviour(pointer)
{
    public Action Destroyed;

    public void OnDestroy()
    {
        Destroyed?.Invoke();
        this.LetGo();
    }
}
