// <copyright company="Vermessungsamt Winterthur">
//      Author: Edgar Butwilowski
//      Copyright (c) Vermessungsamt Winterthur. All rights reserved.
// </copyright>
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using roadwork_portal_service.Model;
using roadwork_portal_service.Configuration;

namespace roadwork_portal_service.Controllers;

[ApiController]
[Route("[controller]")]
public class AppConfigController : ControllerBase
{
    private readonly ILogger<AppConfigController> _logger;

    public AppConfigController(ILogger<AppConfigController> logger)
    {
        _logger = logger;
    }


    // GET /appconfig/?pastdates=false
    [HttpGet]
    [Authorize(Roles = "administrator, territorymanager")]
    public ActionResult<ConfigurationData> GetConfiguration(bool? pastDates = false)
    {
        ConfigurationData result;

        try
        {
            bool pastDatesLocal = false;
            if(pastDates != null)
                pastDatesLocal = (bool)pastDates;
            result = AppConfigController.getConfigurationFromDb(pastDatesLocal);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message);
            result = new ConfigurationData();
            result.errorMessage = "SSP-3";
            return Ok(result);
        }
        return Ok(result);
    }

    // PUT /appconfig/
    [HttpPut]
    [Authorize(Roles = "administrator")]
    public ActionResult<ConfigurationData> UpdateConfiguration([FromBody] ConfigurationData? configData)
    {
        if (configData == null)
        {
            ConfigurationData errorResult = new ConfigurationData();
            _logger.LogInformation("No configuration data provided by user in update configuration process.");
            errorResult.errorMessage = "SSP-0";
            return Ok(errorResult);
        }

        // SKS and KMS sessions contain persistent business data and stable session numbers.
        // The legacy configuration endpoint must never replace them from a date-only array.
        // Use the dedicated Session endpoints to create or update these sessions.
        if (configData.plannedDatesSks != null || configData.plannedDatesKms != null)
        {
            _logger.LogWarning("Rejected legacy SKS/KMS date replacement via AppConfig PUT.");
            return Conflict(new ProblemDetails
            {
                Title = "SKS/KMS sessions cannot be replaced via configuration.",
                Detail = "Save configuration without plannedDatesSks and plannedDatesKms (set both to null). Manage sessions using the Session endpoints.",
                Status = StatusCodes.Status409Conflict
            });
        }

        try
        {
            using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
            {
                pgConn.Open();
                using NpgsqlTransaction trans = pgConn.BeginTransaction();
                NpgsqlCommand updateComm = pgConn.CreateCommand();
                updateComm.CommandText = @"UPDATE ""wtb_ssp_configuration"" SET
                        min_area_size=@min_area_size, max_area_size=@max_area_size";
                updateComm.Parameters.AddWithValue("min_area_size", configData.minAreaSize);
                updateComm.Parameters.AddWithValue("max_area_size", configData.maxAreaSize);
                updateComm.ExecuteNonQuery();

                /*NpgsqlCommand deleteDatesComm = pgConn.CreateCommand();
                deleteDatesComm.CommandText = @"DELETE FROM ""wtb_ssp_config_dates"" WHERE
                        planneddate::timestamp >= CURRENT_DATE";
                deleteDatesComm.ExecuteNonQuery();*/

                DateTime today = DateTime.Today;
                DateTime todayDateOnly = new DateTime(today.Year, today.Month, today.Day, 0,0,0);

                // SKS/KMS date replacement is intentionally disabled above.
                // Session details and references must remain intact.

                // Keep KAP/OKS dates stable: insert additional dates without deleting existing ones.
                // A missing existing date indicates a removal or reschedule request, which must be
                // handled by a dedicated workflow rather than destructive list replacement.
                if (!TryAppendConfigurationDates(pgConn, "KAP", configData.plannedDatesKap, todayDateOnly,
                        out string? kapConflict))
                {
                    trans.Rollback();
                    _logger.LogWarning("Rejected destructive KAP date replacement via AppConfig PUT.");
                    return Conflict(new ProblemDetails
                    {
                        Title = "Existing KAP dates must be preserved.",
                        Detail = kapConflict,
                        Status = StatusCodes.Status409Conflict
                    });
                }

                if (!TryAppendConfigurationDates(pgConn, "OKS", configData.plannedDatesOks, todayDateOnly,
                        out string? oksConflict))
                {
                    trans.Rollback();
                    _logger.LogWarning("Rejected destructive OKS date replacement via AppConfig PUT.");
                    return Conflict(new ProblemDetails
                    {
                        Title = "Existing OKS dates must be preserved.",
                        Detail = oksConflict,
                        Status = StatusCodes.Status409Conflict
                    });
                }

                trans.Commit();
                pgConn.Close();
                return Ok(configData);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message);
            ConfigurationData errorResult = new ConfigurationData();
            errorResult.errorMessage = "SSP-3";
            return Ok(errorResult);
        }

    }

    // Append-only calendar update for legacy KAP/OKS configuration date fields.
    // Existing future dates are never deleted or changed by this endpoint.
    private static bool TryAppendConfigurationDates(NpgsqlConnection pgConn, string dateType,
        DateTime?[]? requestedDates, DateTime today, out string? conflictMessage)
    {
        conflictMessage = null;
        if (requestedDates == null)
            return true;

        HashSet<DateTime> requestedDays = requestedDates
            .Where(date => date.HasValue && date.Value.Date >= today)
            .Select(date => date!.Value.Date)
            .ToHashSet();

        HashSet<DateTime> existingDays = new HashSet<DateTime>();
        using (NpgsqlCommand selectComm = pgConn.CreateCommand())
        {
            selectComm.CommandText = @"SELECT planneddate::date
                FROM ""wtb_ssp_config_dates""
                WHERE date_type = @date_type AND planneddate::timestamp >= CURRENT_DATE";
            selectComm.Parameters.AddWithValue("date_type", dateType);
            using NpgsqlDataReader reader = selectComm.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0))
                    existingDays.Add(reader.GetDateTime(0).Date);
            }
        }

        List<DateTime> missingDays = existingDays.Except(requestedDays).OrderBy(date => date).ToList();
        if (missingDays.Count != 0)
        {
            conflictMessage = $"The {dateType} update would remove or reschedule existing date(s): "
                + string.Join(", ", missingDays.Select(date => date.ToString("yyyy-MM-dd")))
                + ". No dates were changed. Use a dedicated workflow to modify existing dates.";
            return false;
        }

        foreach (DateTime newDay in requestedDays.Except(existingDays).OrderBy(date => date))
        {
            using NpgsqlCommand insertComm = pgConn.CreateCommand();
            insertComm.CommandText = @"INSERT INTO ""wtb_ssp_config_dates""
                (date_type, planneddate) VALUES (@date_type, @planneddate::date)";
            insertComm.Parameters.AddWithValue("date_type", dateType);
            insertComm.Parameters.AddWithValue("planneddate", newDay.ToString("yyyy-MM-dd"));
            insertComm.ExecuteNonQuery();
        }
        return true;
    }

    public static ConfigurationData getConfigurationFromDb(bool pastDates)
    {
        ConfigurationData result = new ConfigurationData();
        // get configuration data from database:
        using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
        {
            pgConn.Open();
            NpgsqlCommand selectComm = pgConn.CreateCommand();

            selectComm.CommandText = @"SELECT min_area_size, max_area_size
                            FROM ""wtb_ssp_configuration""";
            using (NpgsqlDataReader reader = selectComm.ExecuteReader())
            {
                if (reader.Read())
                {
                    result.minAreaSize = reader.IsDBNull(0) ? 0 :
                                reader.GetInt32(0);
                    result.maxAreaSize = reader.IsDBNull(1) ? 0 :
                                reader.GetInt32(1);
                }
            }

            if (pastDates)
            {
                selectComm.CommandText = @"SELECT planneddate, sks_no
                            FROM ""wtb_ssp_config_dates""
                            WHERE date_type='SKS' AND planneddate < current_timestamp
                            ORDER BY planneddate DESC
                            LIMIT 5";
                List<long?> sksNos = new List<long?>();

                using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                {
                    List<DateTime?> plannedDatesSks = new List<DateTime?>();
                    while (reader.Read())
                    {
                        DateTime? dateSks = reader.IsDBNull(0) ? null : reader.GetDateTime(0);

                        if (dateSks != null)
                            plannedDatesSks.Add((DateTime)dateSks);

                        long? sksNo = reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1);
                        if (sksNo != null)
                            sksNos.Add((long)sksNo);
                    }
                    result.plannedDatesSks = plannedDatesSks.ToArray();
                    result.sksNos = sksNos.ToArray();
                }
                selectComm.CommandText = @"SELECT planneddate, sks_no
                            FROM ""wtb_ssp_config_dates""
                            WHERE date_type='KMS' AND planneddate < current_timestamp
                            ORDER BY planneddate DESC
                            LIMIT 5";
                List<long?> kmsNos = new List<long?>();

                using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                {
                    List<DateTime?> plannedDatesKms = new List<DateTime?>();
                    while (reader.Read())
                    {
                        DateTime? dateKms = reader.IsDBNull(0) ? null : reader.GetDateTime(0);

                        if (dateKms != null)
                            plannedDatesKms.Add((DateTime)dateKms);

                        long? kmsNo = reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1);
                        if (kmsNo != null)
                            kmsNos.Add((long)kmsNo);
                    }
                    result.plannedDatesKms = plannedDatesKms.ToArray();
                    result.kmsNos = kmsNos.ToArray();
                }
                selectComm.CommandText = @"SELECT planneddate
                            FROM ""wtb_ssp_config_dates""
                            WHERE date_type='KAP' AND planneddate < current_timestamp
                            ORDER BY planneddate DESC
                            LIMIT 5";
                using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                {
                    List<DateTime?> plannedDatesKap = new List<DateTime?>();
                    while (reader.Read())
                    {
                        DateTime? dateKap = reader.IsDBNull(0) ? null : reader.GetDateTime(0);
                        if (dateKap != null)
                            plannedDatesKap.Add((DateTime)dateKap);
                    }
                    result.plannedDatesKap = plannedDatesKap.ToArray();
                }
                selectComm.CommandText = @"SELECT planneddate
                            FROM ""wtb_ssp_config_dates""
                            WHERE date_type='OKS' AND planneddate < current_timestamp
                            ORDER BY planneddate DESC
                            LIMIT 5";
                using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                {
                    List<DateTime?> plannedDatesOks = new List<DateTime?>();
                    while (reader.Read())
                    {
                        DateTime? dateOks = reader.IsDBNull(0) ? null : reader.GetDateTime(0);
                        if (dateOks != null)
                            plannedDatesOks.Add((DateTime)dateOks);
                    }
                    result.plannedDatesOks = plannedDatesOks.ToArray();
                }
            }
            else
            {
                selectComm.CommandText = @"SELECT date_type, planneddate, sks_no
                            FROM ""wtb_ssp_config_dates""
                            WHERE planneddate::timestamp >= (CURRENT_DATE - INTERVAL '90 days')
                            ORDER BY planneddate ASC";
                using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                {
                    List<DateTime?> plannedDatesSks = new List<DateTime?>();
                    List<DateTime?> plannedDatesKms = new List<DateTime?>();
                    List<DateTime?> plannedDatesKap = new List<DateTime?>();
                    List<DateTime?> plannedDatesOks = new List<DateTime?>();
                    List<long?> sksNos = new List<long?>();
                    List<long?> kmsNos = new List<long?>();
                    while (reader.Read())
                    {
                        string dateType = reader.IsDBNull(0) ? "" : reader.GetString(0);
                        DateTime? plannedDate = reader.IsDBNull(1) ? null : reader.GetDateTime(1);
                        if (plannedDate != null)
                        {
                            if (dateType == "SKS")
                            {
                                plannedDatesSks.Add((DateTime)plannedDate);
                                long? sksNo = reader.IsDBNull(2) ? (long?)null : reader.GetInt64(2);
                                if (sksNo != null)
                                    sksNos.Add((long)sksNo);
                            }
                            if (dateType == "KMS")
                            {
                                plannedDatesKms.Add((DateTime)plannedDate);
                                long? kmsNo = reader.IsDBNull(2) ? (long?)null : reader.GetInt64(2);
                                if (kmsNo != null)
                                    kmsNos.Add((long)kmsNo);
                            }
                            if (dateType == "OKS")
                                plannedDatesOks.Add((DateTime)plannedDate);
                            if (dateType == "KAP")
                                plannedDatesKap.Add((DateTime)plannedDate);
                        }

                    }
                    result.plannedDatesSks = plannedDatesSks.ToArray();
                    result.plannedDatesKms = plannedDatesKms.ToArray();
                    result.plannedDatesOks = plannedDatesOks.ToArray();
                    result.plannedDatesKap = plannedDatesKap.ToArray();
                    result.sksNos = sksNos.ToArray();
                    result.kmsNos = kmsNos.ToArray();
                }

            }


            pgConn.Close();
        }
        return result;
    }

}

