using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Comfort.Common;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

// The game has a class of this name
using TaskCompletionSource = System.Threading.Tasks.TaskCompletionSource;

// A watcher simply watches for the next ItemController.RunNetworkTransaction and resolves its task when 
// that method completes by calling its callback.
// This class also manages the watchers, ensuring they are called in reverse order (LIFO).
// To use simply call NetworkTransactionWatch.WatchNext()
// GridView.AcceptItem has its own copy of RunNetworkTransaction compiled in, which isn't seen here. It doesn't need to be,
// its task only completes after the transaction does
public class NetworkTransactionWatcher : IDisposable
{
    private static readonly Stack<NetworkTransactionWatcher> Watchers = [];

    public static void Enable()
    {
        new NetworkTransactionPatch().Enable();
    }

    public static NetworkTransactionWatcher WatchNext()
    {
        var watcher = new NetworkTransactionWatcher();
        Watchers.Push(watcher);
        return watcher;
    }

    private Callback _innerCallback;
    private bool _started;
    private bool _disposed;
    private readonly TaskCompletionSource _source = new();

    public Task Task => _source.Task;

    protected void Watch(ref Callback callback)
    {
        _innerCallback = callback;
        callback = new Action<IResult>(OnComplete);
        _started = true;
    }

    public bool Started()
    {
        return _started;
    }

    public void Dispose()
    {
        if (_disposed || _started || Watchers.Count == 0)
        {
            return;
        }

        if (Watchers.Peek() != this)
        {
            throw new InvalidOperationException("NetworkTransactionWatcher disposed out of order");
        }

        Watchers.Pop();
        _disposed = true;
        _source.TrySetCanceled();
    }

    private void OnComplete(IResult result)
    {
        // The game never lets go of a delegate it was given, so don't hold on to the original
        Callback innerCallback = _innerCallback;
        _innerCallback = null;

        try
        {
            innerCallback?.Invoke(result);
        }
        catch
        {
            _source.TrySetCanceled();
            throw;
        }

        _source.TrySetResult();
    }

    public class NetworkTransactionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // GridView has its own copy, but never runs one of the operations being watched
#pragma warning disable SPT0002
            return AccessTools.Method(typeof(ItemController), nameof(ItemController.RunNetworkTransaction));
#pragma warning restore SPT0002
        }

        [PatchPrefix]
        [HarmonyPriority(Priority.First)]
        public static void Prefix(ref Callback callback)
        {
            while (Watchers.Count > 0)
            {
                Watchers.Pop().Watch(ref callback);
            }
        }
    }
}
