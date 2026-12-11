using System;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Pynx
{
    internal sealed partial class MockStore
    {
        private static string DatabasePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PYNX", "pynx.db");
        private static string Q(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
        private SQLiteConnection Connect()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath));
            var connection = new SQLiteConnection(new SQLiteConnectionStringBuilder { DataSource = DatabasePath }.ToString());
            connection.Open();
            return connection;
        }
        private static string SqlType(Type t) => t == typeof(byte[]) ? "BLOB" : t == typeof(int) || t == typeof(long) || t == typeof(bool) ? "INTEGER" : "TEXT";
        private static object Encode(object value)
        {
            if (value is DateTime) return ((DateTime)value).ToString("o", CultureInfo.InvariantCulture);
            if (value is decimal) return ((decimal)value).ToString(CultureInfo.InvariantCulture);
            if (value is bool) return (bool)value ? 1 : 0;
            return value;
        }
        private static object Decode(object value, Type t)
        {
            if (value == DBNull.Value || t == typeof(byte[])) return value;
            if (t == typeof(DateTime)) return DateTime.Parse(Convert.ToString(value), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            return Convert.ChangeType(value, t, CultureInfo.InvariantCulture);
        }
        private bool LoadDatabase()
        {
            using (var c = Connect())
            using (var cmd = c.CreateCommand())
            {
                cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='PynxMetadata'";
                if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) return false;
                foreach (var pair in tables)
                {
                    pair.Value.Clear();
                    cmd.CommandText = "SELECT " + string.Join(",", pair.Value.Columns.Cast<DataColumn>().Select(x => Q(x.ColumnName))) + " FROM " + Q(pair.Key);
                    using (var reader = cmd.ExecuteReader())
                        while (reader.Read())
                            pair.Value.Rows.Add(pair.Value.Columns.Cast<DataColumn>().Select(x => Decode(reader[x.ColumnName], x.DataType)).ToArray());
                }
                cmd.CommandText = "SELECT ShowDesignNotices FROM PynxMetadata";
                showDesignNotices = Convert.ToInt32(cmd.ExecuteScalar()) != 0;
                return true;
            }
        }
        private void SaveDatabase()
        {
            using (var c = Connect())
            using (var tx = c.BeginTransaction())
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                foreach (var pair in tables)
                {
                    var columns = pair.Value.Columns.Cast<DataColumn>().ToArray();
                    cmd.CommandText = "CREATE TABLE IF NOT EXISTS " + Q(pair.Key) + " (" + string.Join(",", columns.Select(x => Q(x.ColumnName) + " " + SqlType(x.DataType))) + ")";
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "DELETE FROM " + Q(pair.Key); cmd.ExecuteNonQuery();
                    cmd.CommandText = "INSERT INTO " + Q(pair.Key) + " VALUES (" + string.Join(",", columns.Select((x,i) => "@p" + i)) + ")";
                    cmd.Parameters.Clear();
                    for (int i = 0; i < columns.Length; i++) cmd.Parameters.Add(new SQLiteParameter("@p" + i));
                    foreach (DataRow row in pair.Value.Rows)
                    {
                        for (int i = 0; i < columns.Length; i++) cmd.Parameters[i].Value = Encode(row[i]);
                        cmd.ExecuteNonQuery();
                    }
                    cmd.Parameters.Clear();
                }
                cmd.CommandText = "CREATE TABLE IF NOT EXISTS PynxMetadata (ShowDesignNotices INTEGER)"; cmd.ExecuteNonQuery();
                cmd.CommandText = "DELETE FROM PynxMetadata"; cmd.ExecuteNonQuery();
                cmd.CommandText = "INSERT INTO PynxMetadata VALUES (" + (showDesignNotices ? 1 : 0) + ")"; cmd.ExecuteNonQuery();
                tx.Commit();
            }
        }
    }
}
