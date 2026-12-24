using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace UIFixes;

// The game has a class of this name
using TaskCompletionSource = System.Threading.Tasks.TaskCompletionSource;

// Gives a TaskSerializer its place in the game's update loop. IL2CPP can't take a generic component, so the
// component is only this, and the serializer itself is an ordinary class.
public class TaskSerializerDriver(IntPtr pointer) : MonoBehaviour(pointer)
{
    internal TaskSerializerBase Serializer;

    public void LateUpdate()
    {
        Serializer?.LateUpdate();
    }

    public void OnDisable()
    {
        Serializer?.Cancel();
    }

    public void OnDestroy() => this.LetGo();
}

public abstract class TaskSerializerBase
{
    protected static int GlobalDepth = 0;

    private readonly TaskSerializerDriver _driver;

    // Stays with the game object: when that is disabled or destroyed, the serializer is canceled
    protected TaskSerializerBase(GameObject gameObject)
    {
        _driver = gameObject.AddComponent<TaskSerializerDriver>();
        _driver.Serializer = this;
    }

    // False once it has completed or was canceled
    public bool Active { get; private set; } = true;

    public abstract void Cancel();

    internal abstract void LateUpdate();

    protected void Finish()
    {
        Active = false;
        _driver.Serializer = null;

        // The game object may already be on its way out
        if (_driver != null)
        {
            UnityEngine.Object.Destroy(_driver);
        }
    }
}

public class TaskSerializer<T, TaskT>(GameObject gameObject) : TaskSerializerBase(gameObject)
{
    private int _depth;
    private Func<T, Task<TaskT>> _func;
    private Func<T, TaskT, bool> _canContinue;
    private IEnumerator<T> _enumerator;
    private Task<TaskT> _currentTask;
    private TaskCompletionSource _totalTask;

    public Task Initialize(IEnumerable<T> items, Func<T, Task<TaskT>> func, Func<T, TaskT, bool> canContinue = null)
    {
        _enumerator = items.GetEnumerator();
        _func = func;
        _canContinue = canContinue;

        _currentTask = null;
        _totalTask = new TaskCompletionSource();

        ++GlobalDepth;
        _depth = GlobalDepth;

        LateUpdate();

        return _totalTask.Task;
    }

    public override void Cancel()
    {
        if (_totalTask != null && !_totalTask.Task.IsCompleted)
        {
            _totalTask.TrySetCanceled();
            Complete();
        }
    }

    internal override void LateUpdate()
    {
        if (_totalTask == null || _totalTask.Task.IsCompleted)
        {
            return;
        }

        // There is a child task serializer running
        if (GlobalDepth > _depth)
        {
            return;
        }

        if (_currentTask != null)
        {
            if (_currentTask.IsCanceled)
            {
                Complete();
                return;
            }

            if (!_currentTask.IsCompleted)
            {
                return;
            }

            if (_canContinue != null)
            {
                if (_currentTask.IsFaulted)
                {
                    // There is no result to decide with
                    Plugin.Instance.Logger.LogError(_currentTask.Exception);
                    Complete();
                    return;
                }

                if (!_canContinue(_enumerator.Current, _currentTask.Result))
                {
                    return;
                }
            }
        }

        if (_enumerator.MoveNext())
        {
            _currentTask = _func(_enumerator.Current);
        }
        else
        {
            Complete();
        }
    }

    private void Complete()
    {
        --GlobalDepth;
        _func = null;
        Finish();
        _totalTask.TrySetResult();
    }
}

public class TaskSerializer<T>(GameObject gameObject) : TaskSerializer<T, bool>(gameObject)
{
    public Task Initialize(IEnumerable<T> items, Action<T> action, Func<T, bool> canContinue = null)
    {
        Task<bool> Func(T t)
        {
            action(t);
            return Task.FromResult(true);
        }

        return base.Initialize(items, Func, canContinue != null ? (x, _) => canContinue(x) : null);
    }

    public Task Initialize(IEnumerable<T> items, Func<T, Task> func, Func<T, bool> canContinue = null)
    {
        async Task<bool> Wrapper(T t)
        {
            try
            {
                await func(t);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        return base.Initialize(items, Wrapper, canContinue != null ? (x, _) => canContinue(x) : null);
    }
}
