using System.Data;

namespace ExportSpeedDemo
{
    public static class RawReader
    {
        public static RawResult Read(IDataRecord row)
        {
            return new RawResult
            {
                Id = row.GetInt32(0),
                SerialNumber = row.GetString(1),
                Station = row.GetString(2),
                RecordedAt = row.GetDateTime(3),
                Payload = row.GetString(4)
            };
        }
    }
}
