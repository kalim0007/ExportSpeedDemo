using System.Configuration;

namespace ExportSpeedDemo
{
    public static class Settings
    {
        public static string ConnectionString
        {
            get
            {
                ConnectionStringSettings saved = ConfigurationManager.ConnectionStrings["Demo"];
                return saved != null
                    ? saved.ConnectionString
                    : @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true";
            }
        }
    }
}
