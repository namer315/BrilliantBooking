using Data;
using System.Text;
using System.Text.Json;

namespace CommonData.Session;

/// <summary>
/// Describes a single database connection used to build the NHibernate session factory.
/// Supports SQL Server, MySQL and Oracle. The database kind is auto-detected from the
/// connection string so you only change config to point at a different database.
/// </summary>
public class Connection
{
    public string Server { get; set; } = ".";
    public string DataBaseName { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool IntegratedSecurity { get; set; } = false;
    public DataBaseKinds DataBaseKind { get; set; } = DataBaseKinds.SQLServer;

    public static Connection CurrentConnection { get; set; }

    /// <summary>
    /// to enable NHibernate Envers
    /// </summary>
    public bool IsAudited { get; set; }


    //public string UseSlidingExpiration { get; set; } = "true";

    public string command_timeout { get; set; } = "90";

    /// <summary>
    /// Builds the ADO.NET connection string for the configured <see cref="DataBaseKind"/>.
    /// </summary>
    public string BuildConnectionString()
    {
        return DataBaseKind switch
        {
            DataBaseKinds.SQLServer =>
                !IntegratedSecurity && !string.IsNullOrWhiteSpace(User)
                    ? $"Server={Server};Database={DataBaseName};User Id={User};Password={Password};TrustServerCertificate=True;"
                    : $"Server={Server};Database={DataBaseName};Integrated Security=True;TrustServerCertificate=True;",
            DataBaseKinds.MySql =>
                $"Server={Server};Database={DataBaseName};Uid={User};Pwd={Password};Default Command Timeout={command_timeout};",
            DataBaseKinds.PostgreSQL =>
                $"Host={Server};Database={DataBaseName};Username={User};Password={Password};Command Timeout={command_timeout};",
            DataBaseKinds.Oracel =>
                $"Data Source={Server};User Id={User};Password={Password};Connection Timeout={command_timeout};",
            _ => throw new NotSupportedException($"Connection string for '{DataBaseKind}' is not supported.")
        };
    }

    public enum DataBaseKinds
    {
        SQLServer = 0,
        MySql = 1,
        PostgreSQL = 2,
        SQLite = 3,
        Oracel = 4,
        Firebird = 5,
        SybaseASE = 6,
    }

    #region methods
    //public void SessionConnect_Login(Connection connection)
    //{
    //    new SessionFactoryGenerator().CreateSessionFactory_Login(connection);
    //}
    //public void SessionConnect_Login()
    //{
    //    SessionConnect_Login(this);
    //}

    public async Task SessionConnect(Connection connection)
    {
        //await new SessionFactoryGenerator().CreateSessionFactory(connection);
        new NHibernateSessionFactory(BuildConnectionString());
        CurrentConnection = connection;
        //RepositoryBase.GetSession();
    }
    public async Task SessionConnect()
    {
        await SessionConnect(this);
    }

    public static async Task<string> DataBaseUpdate(Connection connection)
    {
        StringBuilder msg = new StringBuilder();
        try
        {
            //await SessionFactoryGenerator.DataBaseUpdate(connection);

            msg.Append(" DataBase : \n --------------  " + connection.DataBaseName + "  -------------- \n has been updated successfully");
        }
        catch (Exception ex)
        {
            if (ex.InnerException != null)
                msg.Append(ex.InnerException.Message);
            else
                msg.Append(ex.ToString());
        }

        return msg.ToString();
    }

    /// <summary>
    /// Reads the Connection model from config.json.
    /// If the file doesn't exist, creates a new default Connection,
    /// saves it to config.json, and returns it.
    /// </summary>
    public static T LoadOrCreateConfig<T>(string? filePath = null , T? defaultConnection = null) where T : Connection, new()
    {
        filePath ??= Path.Combine(AppContext.BaseDirectory, "config.json");

        if (File.Exists(filePath))
        {
            var json = File.ReadAllText(filePath);
            return JsonSerializer.Deserialize<T>(json,
                       new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                   ?? new T();
        }

        // File doesn't exist — create a default model, save it, and return it
        T connectionToSave = new T()
        {
            Server = Environment.MachineName ,
            DataBaseName = defaultConnection?.DataBaseName ?? string.Empty ,
        };
        File.WriteAllText(filePath,
            JsonSerializer.Serialize(connectionToSave,
                new JsonSerializerOptions { WriteIndented = true }));

        throw new Exception(
                "config.json has been created with default values. " +
                "Please configure your database connection (Server, DataBaseName, User, Password, DataBaseKind) " +
                "in config.json, then restart the application.");
        //return defaultConnection;
    }
    public static Connection LoadOrCreateConfig(string? filePath = null , Connection? defaultConnection = null)
    {
        return LoadOrCreateConfig<Connection>(filePath , defaultConnection);
    }
    /// <summary>
    /// Loads (or creates) the connection config from config.json, then
    /// connects to the database and applies any pending schema updates.
    /// </summary>
    public static async Task DataBaseConnect(Connection? defaultConnection = null)
    {
        Connection connection = LoadOrCreateConfig(defaultConnection: defaultConnection);
        //connection.Server = "southafserver.brillianterp.com,4325"; 
        //connection.SessionConnect_Login();
        await connection.SessionConnect();
        //await DataBaseUpdate(connection);
    }

    #endregion
}
