using Data.Search;
using Data.VO;
using NHibernate;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;

namespace Data;

public class NHibernateRepository
{
    private readonly NHibernateSessionFactory _sessionFactory;

    //public NHibernateRepository(NHibernateSessionFactory sessionFactory)
    //{
    //    ArgumentNullException.ThrowIfNull(sessionFactory);
    //    _sessionFactory = sessionFactory;
    //}

    #region Session management

    // Thread-safe session storage using AsyncLocal
    private static readonly AsyncLocal<ISession> _session = new AsyncLocal<ISession>();
    /// <summary>
    /// Gets or sets the current NHibernate session
    /// </summary>
    public static ISession Session
    {
        get => GetSession();
        set => _session.Value = value;
    }

    /// <summary>
    /// Gets the current open session or creates a new one if needed.
    /// </summary>
    public static ISession GetSession()
    {
        var sessionFactory = NHibernateSessionFactory.SessionFactory;
        if (sessionFactory is null || sessionFactory.IsClosed)
        {
            throw new InvalidOperationException("The NHibernate session factory is not initialized or has been closed.");
        }

        var currentSession = _session.Value;
        if (currentSession is not null)
        {
            if (currentSession.IsOpen)
            {
                return currentSession;
            }

            _session.Value = null;
            currentSession.Dispose();
        }

        var openSession = sessionFactory.OpenSession();
        _session.Value = openSession;
        return openSession;
        //var reusable = TryReuseOrReconnect(_session.Value , "Session reconnect failed, creating new session");
        //if (reusable is not null)
        //    return reusable;

        //_session.Value = OpenTrackedSession(sessionFactory);
        //return _session.Value;
    }

    public static void CloseSession()
    {
        var session = _session.Value;
        _session.Value = null;
        session?.Dispose();
    }

    public static async Task<T> RunWithDedicatedSessionAsync<T>(
        Func<Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        var sessionFactory = NHibernateSessionFactory.SessionFactory;
        if (sessionFactory is null || sessionFactory.IsClosed)
        {
            throw new InvalidOperationException("The NHibernate session factory is not initialized or has been closed.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        ISession previousSession = _session.Value;
        ISession dedicatedSession = sessionFactory.OpenSession();
        _session.Value = dedicatedSession;

        try
        {
            return await operation().ConfigureAwait(false);
        }
        finally
        {
            _session.Value = previousSession;
            dedicatedSession.Dispose();
        }
    }

    /// <summary>
    /// Gets a dedicated session for an async operation
    /// </summary>
    //public static async Task<ISession> GetSessionForAsyncOperation(CancellationToken cancellationToken = default)
    //{
    //    var sessionFactory = SessionFactoryGenerator.SessionFactory;
    //    if (sessionFactory is null || sessionFactory.IsClosed)
    //        return null;

    //    // Fast path: reuse existing open session without locking
    //    if (_session.Value is { IsOpen: true, IsConnected: true } fastPathSession)
    //        return fastPathSession;

    //    // Ensure we don't create multiple sessions simultaneously
    //    await _sessionInitLock.WaitAsync(cancellationToken).ConfigureAwait(false);
    //    try
    //    {
    //        // Double-check after acquiring lock
    //        var reusable = TryReuseOrReconnect(_session.Value , "Async session reconnect failed");
    //        if (reusable is not null)
    //            return reusable;

    //        _session.Value = OpenTrackedSession(sessionFactory);
    //        return _session.Value;
    //    }
    //    finally
    //    {
    //        _sessionInitLock.Release();
    //    }
    //}

    /// <summary>
    /// Runs an operation using a brand-new, dedicated NHibernate session that is isolated from
    /// the ambient <see cref="Session"/> used by the rest of the current logical call flow.
    /// This is intended for background/periodic work (e.g. WinForms timers) that runs concurrently
    /// with user-initiated operations on the same thread/SynchronizationContext, to avoid sharing
    /// a single ISession/ADO connection between unrelated concurrent operations - which NHibernate
    /// does not support and can result in "Invalid operation. The connection is closed." errors.
    /// The previous ambient session (if any) is restored for the caller once the operation completes.
    /// </summary>
    //public static async Task<T> RunWithDedicatedSessionAsync<T>(Func<Task<T>> operation , CancellationToken cancellationToken = default)
    //{
    //    if (operation is null)
    //        throw new ArgumentNullException(nameof(operation));

    //    var sessionFactory = SessionFactoryGenerator.SessionFactory;
    //    if (sessionFactory is null || sessionFactory.IsClosed)
    //        throw new InvalidOperationException("Session factory is not initialized.");

    //    ISession previousSession = _session.Value;
    //    ISession dedicatedSession = OpenTrackedSession(sessionFactory);

    //    // Swap in the dedicated session for this logical async flow only.
    //    // AsyncLocal changes made here flow to the awaited operation below but do not
    //    // leak back into the caller's ambient ExecutionContext once this method returns.
    //    _session.Value = dedicatedSession;
    //    try
    //    {
    //        return await operation().ConfigureAwait(false);
    //    }
    //    finally
    //    {
    //        _session.Value = previousSession;
    //        try
    //        {
    //            dedicatedSession.Dispose();
    //        }
    //        catch (Exception ex)
    //        {
    //            //CurrentLogger.Instance.Error($"Error disposing dedicated session: {ex.Message}" , ex);
    //        }
    //    }
    //}

    /// <summary>
    /// Runs an operation using a brand-new, dedicated NHibernate session (no result value).
    /// See <see cref="RunWithDedicatedSessionAsync{T}"/> for details.
    /// </summary>
    //public static async Task RunWithDedicatedSessionAsync(Func<Task> operation , CancellationToken cancellationToken = default)
    //{
    //    await RunWithDedicatedSessionAsync(async () =>
    //    {
    //        await operation().ConfigureAwait(false);
    //        return true;
    //    } , cancellationToken).ConfigureAwait(false);
    //}

    #endregion Session management

    public virtual async Task Persist<T>(T entity) where T : EntityBase
    {
        ArgumentNullException.ThrowIfNull(entity);

        var session = GetSession();
        using var transaction = session.BeginTransaction();

        try
        {
            await session.PersistAsync(entity);
            transaction.Commit();
        }
        catch
        {
            if (transaction.IsActive)
            {
                transaction.Rollback();
            }

            throw;
        }
    }

    public virtual async Task<T> Merge<T>(T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        var session = GetSession();
        using var transaction = session.BeginTransaction();

        try
        {
            var mergedEntity = await session.MergeAsync(entity);
            transaction.Commit();
            return mergedEntity;
        }
        catch (Exception ex)
        {
            if (transaction.IsActive)
            {
                transaction.Rollback();
            }

            throw;
        }
    }

    public async Task Delete<T>(T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        var session = GetSession();
        using var transaction = session.BeginTransaction();

        try
        {
            await session.DeleteAsync(entity);
            transaction.Commit();
        }
        catch
        {
            if (transaction.IsActive)
            {
                transaction.Rollback();
            }

            throw;
        }
    }


    /// <summary>
    /// Updates a single field on an entity
    /// </summary>
    /// <returns>The number of entities updated or deleted.</returns>
    public virtual async Task<int> Update<T>(T entity , string fieldName , object newValue , CancellationToken cancellationToken = default) where T : EntityBase
    {
        if (entity == null)
            return -1;

        var msg = new StringBuilder();

        var session = GetSession();
        using var transaction = session.BeginTransaction();

        try
        {
            string entityName = CleanTypeName(entity);

            var query = session.CreateQuery($"UPDATE {entityName} SET {fieldName}=:newValue WHERE Id=:id")
                        .SetParameter("newValue" , newValue)
                        .SetParameter("id" , entity.Id);

            int x = await query.ExecuteUpdateAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return x;
        }
        catch
        {
            if (transaction.IsActive)
            {
                transaction.Rollback();
            }

            throw;
        }

        return -1;
    }

    /// <summary>
    /// Updates entities matching a where clause
    /// </summary>
    //public async Task<string> UpdateWhereAsync(EntityBase entity , string fieldName , object newValue , string whereClause , CancellationToken cancellationToken = default)
    //{
    //    if (entity == null || string.IsNullOrEmpty(whereClause))
    //        return "Entity or where clause cannot be null";

    //    var msg = new StringBuilder();
    //    var userTracker = NewTracker(ReminderVO.TriggerKinds.Edit);

    //    try
    //    {
    //        int affectedRows = await ExecuteInTransactionAsync<int>(
    //            async (session , ct) =>
    //            {
    //                var query = session.CreateQuery($"UPDATE {CleanTypeName(entity)} SET {fieldName}=:newValue WHERE {whereClause}")
    //                    .SetParameter("newValue" , newValue);

    //                return await query.ExecuteUpdateAsync(ct).ConfigureAwait(false);
    //            } ,
    //            cancellationToken ,
    //            IsolationLevel.ReadCommitted).ConfigureAwait(false);

    //        string entityName = CleanTypeName(entity);
    //        userTracker.Comments = $"Bulk update of {affectedRows} {entityName} records where {whereClause}";

    //        await afterSavingAsync(userTracker , entity).ConfigureAwait(false);

    //        msg.Append(Localize(
    //            () => $"{DisplayName(entity)}\n تم التحديث بنجاح" ,
    //            () => $"{DisplayName(entity)} was updated successfully"));
    //    }
    //    catch (Exception ex)
    //    {
    //        if (ex.Message.Contains("syntax error"))
    //        {
    //            try
    //            {
    //                // Fall back to full entity merge if the update fails due to syntax error
    //                return await MergeAsync(entity , cancellationToken).ConfigureAwait(false);
    //            }
    //            catch (Exception mergeEx)
    //            {
    //                msg.Clear();
    //                msg.Append(Localize(
    //                    () => $"فشلت عملية التحديث: {mergeEx.Message}" ,
    //                    () => $"Update operation failed: {mergeEx.Message}"));

    //                await loggErrorMessage(entity , msg.ToString() , mergeEx).ConfigureAwait(false);
    //                throw new Exception(msg.ToString() , mergeEx);
    //            }
    //        }

    //        msg.Append(Localize(
    //            () => $"{DisplayName(entity)}\n فشلت عملية التحديث: {ex.Message}" ,
    //            () => $"{DisplayName(entity)} update failed: {ex.Message}"));

    //        await loggErrorMessage(entity , msg.ToString() , ex).ConfigureAwait(false);
    //        throw new Exception(msg.ToString() , ex);
    //    }

    //    return msg.ToString();
    //}
    private static string CleanTypeName(EntityBase entity) => entity.GetType().Name.Replace("Proxy" , "");

    public IReadOnlyList<T> Query<T>(
        string hql,
        IReadOnlyDictionary<string, object>? parameters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hql);

        var session = GetSession();
        var query = session.CreateQuery(hql);

        if (parameters is not null)
        {
            foreach (var parameter in parameters)
            {
                query.SetParameter(parameter.Key, parameter.Value);
            }
        }

        return query.List<T>().ToArray();
    }

    public async Task<IList> RunHQLAsync(string hqlQuery , IList<(string , object)> parameters, Action<IQuery> configureQuery = null)
    {
        var currentSession = GetSession();
        using var transaction = currentSession.BeginTransaction();

        IQuery q = currentSession.CreateQuery(hqlQuery);
        BindHqlParameters(q , parameters);
        configureQuery?.Invoke(q);

        return await q.ListAsync();
    }

    public string ToCountQuery(string hql)
    {
        if (string.IsNullOrWhiteSpace(hql))
            throw new ArgumentNullException(nameof(hql));

        // Remove ORDER BY
        hql = Regex.Replace(
            hql ,
            @"ORDER\s+BY[\s\S]*$" ,
            string.Empty ,
            RegexOptions.IgnoreCase);

        // Find FROM clause
        Match fromMatch = Regex.Match(
            hql ,
            @"\bFROM\s+(\w+)\s+(?:AS\s+)?(\w+)" ,
            RegexOptions.IgnoreCase);

        if (!fromMatch.Success)
            throw new InvalidOperationException("Unable to locate FROM clause.");

        string alias = fromMatch.Groups[2].Value;

        int fromIndex = fromMatch.Index;

        string fromPart = hql.Substring(fromIndex);

        return $"SELECT COUNT(DISTINCT {alias}.Id) {fromPart}";
    }

    public async Task<IList> RunHQLAsync(string hqlQuery , IList<(string , object)> parameters , Pagination pagination , Action<IQuery> configureQuery = null)
    {
        var currentSession = GetSession();
        using var transaction = currentSession.BeginTransaction();

        IQuery q = currentSession.CreateQuery(ToCountQuery(hqlQuery));
        BindHqlParameters(q , parameters);
        pagination.TotalRecords = await q.UniqueResultAsync<long>();

        q = currentSession.CreateQuery(hqlQuery);
        BindHqlParameters(q , parameters);

        q.SetFirstResult(pagination.Offset);       // use model property
        q.SetMaxResults(pagination.PageSize);     // use model property

        configureQuery?.Invoke(q);

        return await q.ListAsync();
    }
    public async Task<IList<T>> RunHQLAsync<T>(string hqlQuery , IList<(string , object)> parameters , Pagination pagination) where T : EntityBase
    {
        var currentSession = GetSession();
        using var transaction = currentSession.BeginTransaction();

        IQuery q = currentSession.CreateQuery(ToCountQuery(hqlQuery));
        BindHqlParameters(q , parameters);
        pagination.TotalRecords = await q.UniqueResultAsync<long>();

        q = currentSession.CreateQuery(hqlQuery);
        BindHqlParameters(q , parameters);

        q.SetFirstResult(pagination.Offset);       // use model property
        q.SetMaxResults(pagination.PageSize);     // use model property

        return await q.ListAsync<T>();
    }

    public async Task<IList<T>> RunHQLAsync<T>(
        string hqlQuery,
        IList<(string, object)> parameters,
        Pagination pagination,
        CancellationToken cancellationToken) where T : EntityBase
    {
        cancellationToken.ThrowIfCancellationRequested();

        var currentSession = GetSession();
        using var transaction = currentSession.BeginTransaction();

        IQuery countQuery = currentSession.CreateQuery(ToCountQuery(hqlQuery));
        BindHqlParameters(countQuery, parameters);
        pagination.TotalRecords = await countQuery.UniqueResultAsync<long>(cancellationToken).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        IQuery q = currentSession.CreateQuery(hqlQuery);
        BindHqlParameters(q, parameters);

        q.SetFirstResult(pagination.Offset);
        q.SetMaxResults(pagination.PageSize);

        return await q.ListAsync<T>(cancellationToken).ConfigureAwait(false);
    }
    private static void BindHqlParameters(IQuery query , IEnumerable<(string , object)> parameters)
    {
        foreach (var (name , value) in parameters)
        {
            if (value is IEnumerable enumerable && value is not string)
                query.SetParameterList(name , enumerable);
            else
                query.SetParameter(name , value);
        }
    }
}
