using System;
using System.Collections.Generic;
using System.Text;

namespace Data.Extensions;

public static class TaskExtensions
{
    public static async Task WithCallbacks(
        this Task task ,
        Action? onStarted = null ,
        Action? onCompleted = null)
    {
        onStarted?.Invoke();

        try
        {
            await task.ConfigureAwait(false);
        }
        finally
        {
            onCompleted?.Invoke();
        }
    }

    public static async Task<T> WithCallbacks<T>(
        this Task<T> task ,
        Action? onStarted = null ,
        Action? onCompleted = null)
    {
        onStarted?.Invoke();

        try
        {
            return await task.ConfigureAwait(false);
        }
        finally
        {
            onCompleted?.Invoke();
        }
    }
}
