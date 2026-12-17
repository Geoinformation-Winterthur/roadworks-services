using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetTopologySuite.Geometries;
using Npgsql;
using roadwork_portal_service.Configuration;
using roadwork_portal_service.Constants;
using roadwork_portal_service.DAO;
using roadwork_portal_service.Extensions;
using roadwork_portal_service.Helper;
using roadwork_portal_service.Mappers;
using roadwork_portal_service.Model;

namespace roadwork_portal_service.Controllers
{
    [ApiController]
    [Route(ApiRoutes.RoadWorkNeed)]
    public class RoadWorkNeedController : ControllerBase
    {
        private readonly ILogger<RoadWorkNeedController> _logger;
        private IConfiguration Configuration { get; }

        public RoadWorkNeedController(ILogger<RoadWorkNeedController> logger,
                        IConfiguration configuration)
        {
            _logger = logger;
            this.Configuration = configuration;
        }

        // GET roadworkneed/?year=2023&uuids=...&roadworkactivityuuid=...
        [HttpGet]
        [Authorize(Roles = "view,orderer,trefficmanager,territorymanager,administrator")]
        public IEnumerable<RoadWorkNeedFeature> GetNeeds(int? relevance,
                DateTime? dateOfCreation, int? year, string? uuids,
                string? roadWorkActivityUuid, string? name,
                string? areaManagerUuid, string? ordererUuid,
                bool? onlyMyNeeds, string? status, DateTime? finishOptimumTo, 
                string? intersectsActivityUuid,
                bool summary = false, bool? isMinorWork = null, bool analysis = false)
        {
            List<RoadWorkNeedFeature> projectsFromDb = new List<RoadWorkNeedFeature>();
            try
            {
                // clean up parameters and set default values
                year ??= 0;
                uuids = uuids?.Trim().ToLower() ?? "";
                roadWorkActivityUuid = roadWorkActivityUuid?.Trim().ToLower() ?? "";
                intersectsActivityUuid = intersectsActivityUuid?.Trim().ToLower() ?? "";
                name = name?.Trim().ToLower() ?? "";
                status = status?.Trim().ToLower() ?? "";
                string[] statusArray = status.Split(",");
                areaManagerUuid = areaManagerUuid?.Trim().ToLower() ?? "";
                ordererUuid = ordererUuid?.Trim().ToLower() ?? "";
                onlyMyNeeds ??= false;

                // get the user
                User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);

                // get data of current user from database:
                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {
                    pgConn.Open();
                    NpgsqlCommand selectComm = pgConn.CreateCommand();
                    selectComm.CommandText = @"SELECT r.uuid, r.name, r.orderer, r.is_minor_work,
                            u.first_name, u.last_name, o.name as orgname, r.finish_early_to,
                            r.finish_optimum_to, r.finish_late_to, p.code, r.status as statusname,
                            r.description, r.still_relevant, r.decline,
                            r.created, r.last_modified, u.e_mail,
                            r.relevance, r.feedback_given,
                            r.note_of_area_man, r.area_man_note_date,
                            n.first_name as area_manager_first_name, n.last_name as area_manager_last_name,
                            r.private, r.section, r.comment, r.url, o.is_civil_eng, o.abbreviation,
                            r.overarching_measure, r.desired_year_from, r.desired_year_to,
                            r.has_sponge_city_meas, r.is_sponge_1_1, r.is_sponge_1_2,
                            r.is_sponge_1_3, r.is_sponge_1_4, r.is_sponge_1_5, r.is_sponge_1_6,
                            r.is_sponge_1_7, r.is_sponge_1_8, r.is_sponge_2_1, r.is_sponge_2_2,
                            r.is_sponge_2_3, r.is_sponge_2_4, r.is_sponge_2_5, r.is_sponge_2_6,
                            r.is_sponge_2_7, r.is_sponge_3_1, r.is_sponge_3_2, r.is_sponge_3_3,
                            r.is_sponge_4_1, r.is_sponge_4_2, r.is_sponge_5_1, r.delete_reason,
                            r.geom, r.construction_duration_days, r.acquisition_planned, 
                            appr.uuid as uuid_approvals, appr.uuid_roadwork_need, appr.uuid_roadwork_activity,
                            appr.approval_required, appr.strg_approval_required, appr.bafu_approval_required,
                            appr.lsv_approval_required, appr.ssv_approval_required, appr.wwg_approval_required,
                            appr.eri_approval_required, appr.pbg_approval_required, appr.ebg_approval_required,
                            appr.awel_approval_required, appr.esti_approval_required, appr.other_approval_required,
                            appr.other_approval_details";

                    if (analysis)
                        selectComm.CommandText += @", (SELECT ARRAY[m.name::text, BTRIM(CONCAT_WS(' ', gm.first_name, gm.last_name))] FROM ""wtb_ssp_managementareas"" m
                            LEFT JOIN ""wtb_ssp_users"" gm ON m.manager = gm.uuid
                            WHERE ST_Intersects(r.geom, m.geom)
                              AND ST_Area(ST_Intersection(r.geom, m.geom)) > 0
                            ORDER BY ST_Area(ST_Intersection(r.geom, m.geom)) DESC, m.uuid LIMIT 1) AS analysis_management_area";

                    if (uuids == "" && roadWorkActivityUuid != "")
                    {
                        selectComm.CommandText += ", an.uuid_roadwork_activity, an.activityrelationtype, an.is_primary";
                    }

                    selectComm.CommandText += @" FROM ""wtb_ssp_roadworkneeds"" r
                        LEFT JOIN ""wtb_ssp_users"" u ON r.orderer = u.uuid
                        LEFT JOIN ""wtb_ssp_organisationalunits"" o ON u.org_unit = o.uuid
                        LEFT JOIN ""wtb_ssp_priorities"" p ON r.priority = p.code
                        LEFT JOIN ""wtb_ssp_users"" n ON r.area_man_of_note = n.uuid
                        LEFT JOIN ""wtb_ssp_roadwork_approvals"" appr ON r.uuid = appr.uuid_roadwork_need";

                    if (uuids == "")
                    {
                        if (roadWorkActivityUuid != "")
                        {
                            selectComm.CommandText += @" LEFT JOIN ""wtb_ssp_activities_to_needs"" an ON an.uuid_roadwork_need = r.uuid";
                        }
                        else if (intersectsActivityUuid != "")
                        {
                            selectComm.CommandText += @" LEFT JOIN ""wtb_ssp_roadworkactivities"" act ON act.uuid = @act_uuid";
                            selectComm.Parameters.AddWithValue("act_uuid", new Guid(intersectsActivityUuid));
                        }
                    }

                    selectComm.CommandText += " WHERE (r.private = false OR r.orderer = @orderer_uuid)";
                    selectComm.Parameters.AddWithValue("orderer_uuid", new Guid(userFromDb.uuid));

                    if (uuids != "")
                    {
                        List<Guid> uuidsList = new List<Guid>();

                        foreach (string uuid in uuids.Split(","))
                        {
                            if (uuid != null && uuid != "")
                            {
                                uuidsList.Add(new Guid(uuid));
                            }
                        }
                        selectComm.CommandText += " AND r.uuid = ANY (:uuids)";
                        selectComm.Parameters.AddWithValue("uuids", uuidsList);

                    }
                    else if (roadWorkActivityUuid != "")
                    {
                        selectComm.CommandText += " AND an.uuid_roadwork_activity = @act_uuid";
                        selectComm.Parameters.AddWithValue("act_uuid", new Guid(roadWorkActivityUuid));
                    }
                    else if (intersectsActivityUuid != "")
                    {
                        selectComm.CommandText += " AND ST_Intersects(act.geom, r.geom)";
                    }
                    else
                    {
                        if (year != 0)
                        {
                            selectComm.CommandText += " AND EXTRACT(YEAR FROM r.finish_optimum_to) = @year";
                            selectComm.Parameters.AddWithValue("year", year);
                        }

                        if (name != "")
                        {
                            selectComm.CommandText += " AND LOWER(r.name) LIKE @name";
                            selectComm.Parameters.AddWithValue("name", "%" + name + "%");
                        }

                        if (relevance != null)
                        {
                            selectComm.CommandText += " AND r.relevance = @relevance";
                            selectComm.Parameters.AddWithValue("relevance", relevance);
                        }

                        if (dateOfCreation != null)
                        {
                            selectComm.CommandText += " AND r.created = @created";
                            selectComm.Parameters.AddWithValue("created", dateOfCreation);
                        }

                        if (finishOptimumTo != null)
                        {
                            selectComm.CommandText += " AND r.finish_optimum_to = @finish_optimum_to";
                            selectComm.Parameters.AddWithValue("finish_optimum_to", finishOptimumTo);
                        }

                        if (ordererUuid != "")
                        {
                            selectComm.CommandText += " AND r.orderer = @orderer";
                            selectComm.Parameters.AddWithValue("orderer", new Guid(ordererUuid));
                        }

                        if ((bool)onlyMyNeeds)
                        {
                            selectComm.CommandText += " AND r.orderer = @orderer_uuid";
                        }

                        if (isMinorWork != null)
                        {
                            selectComm.CommandText += " AND r.is_minor_work = @is_minor_work";
                            selectComm.Parameters.AddWithValue("is_minor_work", isMinorWork);
                        }

                        if (statusArray[0] != "")
                        {
                            selectComm.CommandText += " AND (r.status=@status0";
                            selectComm.Parameters.AddWithValue("status0", statusArray[0]);

                            if (statusArray.Length > 1)
                            {
                                for (int i = 1; i < statusArray.Length; i++)
                                {
                                    selectComm.CommandText += " OR ";
                                    selectComm.CommandText += "r.status=@status" + i;
                                    selectComm.Parameters.AddWithValue("status" + i, statusArray[i]);
                                }
                            }
                            selectComm.CommandText += ")";
                        }
                    }

                    List<RoadWorkNeedFeature> projectsFromDbTemp = new List<RoadWorkNeedFeature>();

                    using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                    {
                        RoadWorkNeedFeature needFeatureFromDb;
                        while (reader.Read())
                        {
                            needFeatureFromDb = new RoadWorkNeedFeature();
                            needFeatureFromDb.properties.approvals = RoadWorkApprovalsMapper.FromReader(reader);
                        if (analysis)
                        {
                            needFeatureFromDb.properties.analysisDataIncluded = true;
                            var areaOrdinal = reader.GetOrdinal("analysis_management_area");
                            if (!reader.IsDBNull(areaOrdinal))
                            {
                                var area = reader.GetFieldValue<string[]>(areaOrdinal);
                                needFeatureFromDb.properties.analysisManagementArea = area[0];
                                needFeatureFromDb.properties.analysisManagementManager = string.IsNullOrWhiteSpace(area[1]) ? null : area[1];
                            }
                        }
                            needFeatureFromDb.properties.uuid =
                                    reader.IsDBNull(reader.GetOrdinal("uuid")) ?
                                        "" : reader.GetGuid(reader.GetOrdinal("uuid")).ToString();
                            needFeatureFromDb.properties.name =
                                    reader.IsDBNull(reader.GetOrdinal("name")) ?
                                        "" : reader.GetString(reader.GetOrdinal("name"));
                            User orderer = new User();
                            orderer.uuid = reader.IsDBNull(reader.GetOrdinal("orderer")) ? "" : reader.GetGuid(reader.GetOrdinal("orderer")).ToString();
                            orderer.firstName = reader.IsDBNull(reader.GetOrdinal("first_name")) ? "" : reader.GetString(reader.GetOrdinal("first_name"));
                            orderer.lastName = reader.IsDBNull(reader.GetOrdinal("last_name")) ? "" : reader.GetString(reader.GetOrdinal("last_name"));
                            OrganisationalUnit orgUnit = new OrganisationalUnit();
                            orgUnit.name = reader.IsDBNull(reader.GetOrdinal("orgname")) ? "" : reader.GetString(reader.GetOrdinal("orgname"));
                            orderer.organisationalUnit = orgUnit;
                            needFeatureFromDb.properties.orderer = orderer;
                            needFeatureFromDb.properties.finishEarlyTo = reader.IsDBNull(reader.GetOrdinal("finish_early_to")) ? DateTime.MinValue : reader.GetDateTime(reader.GetOrdinal("finish_early_to"));
                            needFeatureFromDb.properties.finishOptimumTo = reader.IsDBNull(reader.GetOrdinal("finish_optimum_to")) ? DateTime.MinValue : reader.GetDateTime(reader.GetOrdinal("finish_optimum_to"));
                            needFeatureFromDb.properties.finishLateTo = reader.IsDBNull(reader.GetOrdinal("finish_late_to")) ? DateTime.MinValue : reader.GetDateTime(reader.GetOrdinal("finish_late_to"));
                            Priority priority = new Priority();
                            priority.code = reader.IsDBNull(reader.GetOrdinal("code")) ? "" : reader.GetString(reader.GetOrdinal("code"));
                            needFeatureFromDb.properties.priority = priority;
                            needFeatureFromDb.properties.status = reader.IsDBNull(reader.GetOrdinal("statusname")) ? "" : reader.GetString(reader.GetOrdinal("statusname"));
                            needFeatureFromDb.properties.description = reader.IsDBNull(reader.GetOrdinal("description")) ? "" : reader.GetString(reader.GetOrdinal("description"));
                            needFeatureFromDb.properties.created = reader.IsDBNull(reader.GetOrdinal("created")) ? DateTime.MinValue : reader.GetDateTime(reader.GetOrdinal("created"));
                            needFeatureFromDb.properties.lastModified = reader.IsDBNull(reader.GetOrdinal("last_modified")) ? DateTime.MinValue : reader.GetDateTime(reader.GetOrdinal("last_modified"));
                            needFeatureFromDb.properties.orderer.mailAddress = reader.IsDBNull(reader.GetOrdinal("e_mail")) ? "" : reader.GetString(reader.GetOrdinal("e_mail"));
                            needFeatureFromDb.properties.noteOfAreaManager = reader.IsDBNull(reader.GetOrdinal("note_of_area_man")) ? "" : reader.GetString(reader.GetOrdinal("note_of_area_man"));
                            needFeatureFromDb.properties.areaManagerNoteDate = reader.IsDBNull(reader.GetOrdinal("area_man_note_date")) ? DateTime.MinValue : reader.GetDateTime(reader.GetOrdinal("area_man_note_date"));

                            User areaManagerOfNote = new User();
                            areaManagerOfNote.firstName = reader.IsDBNull(reader.GetOrdinal("area_manager_first_name")) ? "" : reader.GetString(reader.GetOrdinal("area_manager_first_name"));
                            areaManagerOfNote.lastName = reader.IsDBNull(reader.GetOrdinal("area_manager_last_name")) ? "" : reader.GetString(reader.GetOrdinal("area_manager_last_name"));
                            needFeatureFromDb.properties.areaManagerOfNote = areaManagerOfNote;

                            needFeatureFromDb.properties.isPrivate = reader.IsDBNull(reader.GetOrdinal("private")) ? true : reader.GetBoolean(reader.GetOrdinal("private"));
                            needFeatureFromDb.properties.stillRelevant = reader.IsDBNull(reader.GetOrdinal("still_relevant")) ? true : reader.GetBoolean(reader.GetOrdinal("still_relevant"));
                            needFeatureFromDb.properties.feedbackGiven = reader.IsDBNull(reader.GetOrdinal("feedback_given")) ? true : reader.GetBoolean(reader.GetOrdinal("feedback_given"));
                            needFeatureFromDb.properties.decline = reader.IsDBNull(reader.GetOrdinal("decline")) ? true : reader.GetBoolean(reader.GetOrdinal("decline"));
                            needFeatureFromDb.properties.section = reader.IsDBNull(reader.GetOrdinal("section")) ? "" : reader.GetString(reader.GetOrdinal("section"));
                            needFeatureFromDb.properties.comment = reader.IsDBNull(reader.GetOrdinal("comment")) ? "" : reader.GetString(reader.GetOrdinal("comment"));
                            needFeatureFromDb.properties.url = reader.IsDBNull(reader.GetOrdinal("url")) ? "" : reader.GetString(reader.GetOrdinal("url"));
                            needFeatureFromDb.properties.orderer.organisationalUnit.isCivilEngineering = reader.IsDBNull(reader.GetOrdinal("is_civil_eng")) ? false : reader.GetBoolean(reader.GetOrdinal("is_civil_eng"));

                            orgUnit.abbreviation = reader.IsDBNull(reader.GetOrdinal("abbreviation")) ? "" : reader.GetString(reader.GetOrdinal("abbreviation"));

                            needFeatureFromDb.properties.overarchingMeasure = reader.IsDBNull(reader.GetOrdinal("overarching_measure")) ? false : reader.GetBoolean(reader.GetOrdinal("overarching_measure"));
                            needFeatureFromDb.properties.desiredYearFrom = reader.IsDBNull(reader.GetOrdinal("desired_year_from")) ? null : reader.GetInt32(reader.GetOrdinal("desired_year_from"));
                            needFeatureFromDb.properties.desiredYearTo = reader.IsDBNull(reader.GetOrdinal("desired_year_to")) ? null : reader.GetInt32(reader.GetOrdinal("desired_year_to"));

                            needFeatureFromDb.properties.constructionDurationDays = reader.GetNullableInt("construction_duration_days");
                            needFeatureFromDb.properties.acquisitionPlanned = reader.GetStringOrEmpty("acquisition_planned");

                            needFeatureFromDb.properties.isMinorWork = reader.GetNullableBoolean("is_minor_work") ?? false; // minor work (Kleinmassnahmen), default: false

                            needFeatureFromDb.properties.hasSpongeCityMeasures = reader.IsDBNull(reader.GetOrdinal("has_sponge_city_meas")) ? false : reader.GetBoolean(reader.GetOrdinal("has_sponge_city_meas"));

                            List<string> spongeCityMeasures = new List<string>();
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_1")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_1"))) spongeCityMeasures.Add("1.1");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_2")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_2"))) spongeCityMeasures.Add("1.2");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_3")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_3"))) spongeCityMeasures.Add("1.3");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_4")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_4"))) spongeCityMeasures.Add("1.4");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_5")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_5"))) spongeCityMeasures.Add("1.5");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_6")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_6"))) spongeCityMeasures.Add("1.6");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_7")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_7"))) spongeCityMeasures.Add("1.7");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_1_8")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_1_8"))) spongeCityMeasures.Add("1.8");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_1")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_1"))) spongeCityMeasures.Add("2.1");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_2")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_2"))) spongeCityMeasures.Add("2.2");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_3")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_3"))) spongeCityMeasures.Add("2.3");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_4")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_4"))) spongeCityMeasures.Add("2.4");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_5")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_5"))) spongeCityMeasures.Add("2.5");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_6")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_6"))) spongeCityMeasures.Add("2.6");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_2_7")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_2_7"))) spongeCityMeasures.Add("2.7");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_3_1")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_3_1"))) spongeCityMeasures.Add("3.1");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_3_2")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_3_2"))) spongeCityMeasures.Add("3.2");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_3_3")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_3_3"))) spongeCityMeasures.Add("3.3");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_4_1")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_4_1"))) spongeCityMeasures.Add("4.1");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_4_2")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_4_2"))) spongeCityMeasures.Add("4.2");
                            if (!reader.IsDBNull(reader.GetOrdinal("is_sponge_5_1")) && reader.GetBoolean(reader.GetOrdinal("is_sponge_5_1"))) spongeCityMeasures.Add("5.1");

                            needFeatureFromDb.properties.spongeCityMeasures = spongeCityMeasures.ToArray();

                            if (!reader.IsDBNull(reader.GetOrdinal("delete_reason")))
                                needFeatureFromDb.properties.deleteReason =
                                    reader.GetString(reader.GetOrdinal("delete_reason"));

                            Polygon ntsPoly =
                                    reader.IsDBNull(reader.GetOrdinal("geom")) ?
                                            Polygon.Empty : reader.GetValue(reader.GetOrdinal("geom")) as Polygon;
                            needFeatureFromDb.geometry = new RoadworkPolygon(ntsPoly);

                            if (roadWorkActivityUuid != "")
                            {
                                needFeatureFromDb.properties.roadWorkActivityUuid =
                                            reader.IsDBNull(reader.GetOrdinal("uuid_roadwork_activity")) ?
                                                    "" : reader.GetGuid(reader.GetOrdinal("uuid_roadwork_activity")).ToString();
                                needFeatureFromDb.properties.activityRelationType =
                                            reader.IsDBNull(reader.GetOrdinal("activityrelationtype")) ?
                                                    "" : reader.GetString(reader.GetOrdinal("activityrelationtype"));
                                needFeatureFromDb.properties.isPrimary =
                                            reader.IsDBNull(reader.GetOrdinal("is_primary")) ?
                                                    false : reader.GetBoolean(reader.GetOrdinal("is_primary"));
                            }

                            needFeatureFromDb.properties.isEditingAllowed = false;                           

                            projectsFromDbTemp.Add(needFeatureFromDb);

                        }
                    }


                    foreach (RoadWorkNeedFeature needFeatureFromDb in projectsFromDbTemp)
                    {                        
                        needFeatureFromDb.properties.isEditingAllowed = false;

                        string mailOfLoggedInUser = User.FindFirstValue(ClaimTypes.Email);
                        
                        if (User.IsInRole("administrator"))
                        {
                            needFeatureFromDb.properties.isEditingAllowed = true;
                            continue;
                        }
                        
                        if (needFeatureFromDb.properties.orderer?.mailAddress == mailOfLoggedInUser)
                        {
                            using (NpgsqlCommand selectActivityRelComm = pgConn.CreateCommand())
                            {
                                selectActivityRelComm.CommandText = @"
                                    SELECT uuid_roadwork_activity, activityrelationtype
                                    FROM ""wtb_ssp_activities_to_needs""
                                    WHERE uuid_roadwork_need = @uuid";
                                selectActivityRelComm.Parameters.AddWithValue("uuid", new Guid(needFeatureFromDb.properties.uuid));

                                bool foundAssignedNeed = false;

                                using (NpgsqlDataReader reader = selectActivityRelComm.ExecuteReader())
                                {
                                    while (reader.Read())
                                    {
                                        string activityUuid = reader.IsDBNull(0) ? "" : reader.GetGuid(0).ToString();
                                        string relationType = reader.IsDBNull(1) ? "" : reader.GetString(1);                                        

                                        if (string.IsNullOrEmpty(needFeatureFromDb.properties.roadWorkActivityUuid))
                                            needFeatureFromDb.properties.roadWorkActivityUuid = activityUuid;

                                        if (string.IsNullOrEmpty(needFeatureFromDb.properties.activityRelationType))
                                            needFeatureFromDb.properties.activityRelationType = relationType;

                                        if (relationType == "assignedneed")
                                        {
                                            foundAssignedNeed = true;
                                            //break; 
                                        }
                                    }
                                }

                                // Editing is not allowed when assignedneed relation exists
                                needFeatureFromDb.properties.isEditingAllowed = !foundAssignedNeed;
                            }
                        }
                    }
                                                                


                    foreach (RoadWorkNeedFeature needFeatureFromDb in projectsFromDbTemp)
                        {
                            NpgsqlCommand selectDocAttsComm = pgConn.CreateCommand();
                            selectDocAttsComm.CommandText = "SELECT uuid, filename " +
                                "FROM \"wtb_ssp_documents\" " +
                                "WHERE roadworkneed=@roadworkneed";
                            selectDocAttsComm.Parameters.AddWithValue("roadworkneed", new Guid(needFeatureFromDb.properties.uuid));

                            List<DocumentAttributes> multipleDocumentsAttributes = new List<DocumentAttributes>();
                            using (NpgsqlDataReader docsReader = selectDocAttsComm.ExecuteReader())
                            {
                                DocumentAttributes documentAttributes;
                                while (docsReader.Read())
                                {
                                    if (!docsReader.IsDBNull(0))
                                    {
                                        documentAttributes = new DocumentAttributes();
                                        documentAttributes.uuid = docsReader.GetGuid(0).ToString();
                                        documentAttributes.filename = "";
                                        if (!docsReader.IsDBNull(1))
                                        {
                                            documentAttributes.filename = docsReader.GetString(1);
                                        }
                                        multipleDocumentsAttributes.Add(documentAttributes);
                                    }
                                }
                            }
                            needFeatureFromDb.properties.documentAtts = multipleDocumentsAttributes.ToArray();
                        }

                    foreach (RoadWorkNeedFeature needFeatureFromDb in projectsFromDbTemp)
                    {
                        NpgsqlCommand selectCostsComm =
                            _CreatePreparedStatementForGetCosts(needFeatureFromDb.properties.uuid, pgConn);
                        using (NpgsqlDataReader reader = selectCostsComm.ExecuteReader())
                        {
                            List<Costs> costsOfRoadwork = new List<Costs>();
                            while (reader.Read())
                            {
                                Costs costs = new Costs();
                                if (!reader.IsDBNull(0)) costs.uuid = reader.GetGuid(0).ToString();
                                if (!reader.IsDBNull(1)) costs.costs = reader.GetDecimal(1);
                                if (!reader.IsDBNull(2)) costs.projectType = reader.GetString(2);
                                if (!reader.IsDBNull(3)) costs.costsComment = reader.GetString(3);
                                if (!reader.IsDBNull(4)) costs.erpNumber = reader.GetString(4);
                                costsOfRoadwork.Add(costs);
                            }
                            needFeatureFromDb.properties.costs = costsOfRoadwork.ToArray();
                        }
                    }

                    if (areaManagerUuid != "")
                    {
                        foreach (RoadWorkNeedFeature needFeatureFromDb in projectsFromDbTemp)
                        {
                            NpgsqlCommand selectManAreaComm = pgConn.CreateCommand();
                            selectManAreaComm.CommandText = @"SELECT am.uuid
                                            FROM ""wtb_ssp_managementareas"" m
                                            LEFT JOIN ""wtb_ssp_users"" am ON m.manager = am.uuid
                                            WHERE ST_Area(ST_Intersection(@geom, m.geom)) > 0
                                            ORDER BY ST_Area(ST_Intersection(@geom, m.geom)) DESC
                                            LIMIT 1";
                            selectManAreaComm.Parameters.AddWithValue("geom", needFeatureFromDb.geometry.getNtsPolygon());

                            using (NpgsqlDataReader selectManAreaReader = selectManAreaComm.ExecuteReader())
                            {
                                if (selectManAreaReader.Read())
                                {
                                    string areaManagerUuidFromDb = selectManAreaReader.IsDBNull(0) ? "" : selectManAreaReader.GetGuid(0).ToString();
                                    if (areaManagerUuid == areaManagerUuidFromDb)
                                        projectsFromDb.Add(needFeatureFromDb);
                                }
                            }
                        }

                    }
                    else
                    {
                        projectsFromDb = projectsFromDbTemp;
                    }
                    pgConn.Close();
                }

                return projectsFromDb.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex.Message);
                RoadWorkNeedFeature roadWorkNeedFeature = new RoadWorkNeedFeature();
                roadWorkNeedFeature.errorMessage = "SSP-3";
                projectsFromDb = new List<RoadWorkNeedFeature>();
                projectsFromDb.Add(roadWorkNeedFeature);
                return projectsFromDb;
            }

        }

        // POST roadworkneed/
        [HttpPost]
        [Authorize(Roles = "orderer,territorymanager,administrator")]
        public ActionResult<RoadWorkNeedFeature> AddNeed([FromBody] RoadWorkNeedFeature roadWorkNeedFeature, bool isDryRun = false)
        {
            try
            {
                User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);
                roadWorkNeedFeature.properties.orderer = userFromDb;

                Polygon roadWorkNeedPoly = roadWorkNeedFeature.geometry.getNtsPolygon();
                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {
                    pgConn.Open();
                    if (roadWorkNeedFeature.properties.name == null || roadWorkNeedFeature.properties.name == "")
                    {
                        roadWorkNeedFeature.properties.name = HelperFunctions.getAddressNames(roadWorkNeedPoly, pgConn);
                    }
                }

                ConfigurationData configData = AppConfigController.getConfigurationFromDb(false);

                RoadWorkNeedDAO roadWorkNeedDAO = new RoadWorkNeedDAO(isDryRun);
                roadWorkNeedFeature = roadWorkNeedDAO.Insert(roadWorkNeedFeature, configData);

                if (roadWorkNeedFeature.errorMessage == "SSP-23")
                    _logger.LogWarning("The provided roadworkneed data has no valid description or constructionDurationDays (must be >= 0) attribute value." +
                                " But description and constructionDurationDays are mandatory.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-7")
                    _logger.LogWarning("Roadworkneed Polygon has less than 3 coordinates.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-8")
                    _logger.LogWarning("Roadworkneed area is less than or equal " + configData.minAreaSize + "qm.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-16")
                    _logger.LogWarning("Roadworkneed area is less than or equal " + configData.minAreaSize + "qm.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-22")
                    _logger.LogWarning("No roadworkneed data received.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-26")
                    _logger.LogWarning("URI of given roadwork need is not valid.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-27")
                    _logger.LogWarning("The given desired year value of a newly created roadwork need is invalid.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-30")
                    _logger.LogWarning("Provided roadwork need has no time factor.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-38")
                    _logger.LogWarning("If sponge city measure is activated then at least one sponge city measure must be provided.");
                else if (roadWorkNeedFeature.errorMessage == "SSP-40")
                    _logger.LogWarning("Roadwork need is from civil engineering but one or more required cost " +
                        "estrimation attribute values are missing.");


                return Ok(roadWorkNeedFeature);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex.Message);
                roadWorkNeedFeature.errorMessage = "SSP-3";
                return Ok(roadWorkNeedFeature);
            }

        }

        // PUT roadworkneed/
        [HttpPut]
        [Authorize(Roles = "orderer,territorymanager,administrator")]
        public ActionResult<RoadWorkNeedFeature> UpdateNeed([FromBody] RoadWorkNeedFeature roadWorkNeedFeature)
        {

            try
            {

                if (roadWorkNeedFeature == null)
                {
                    _logger.LogWarning("No roadworkneed data received.");
                    RoadWorkNeedFeature errorObj = new RoadWorkNeedFeature();
                    errorObj.errorMessage = "SSP-22";
                    return Ok(errorObj);
                }

                if (string.IsNullOrEmpty(roadWorkNeedFeature.properties.description))
                {
                    _logger.LogWarning("The provided roadworkneed data has no description attribute value." +
                                " But description is mandatory.");
                    roadWorkNeedFeature.errorMessage = "SSP-23";
                    return Ok(roadWorkNeedFeature);
                }
                roadWorkNeedFeature.properties.description = roadWorkNeedFeature.properties.description.Trim();

                // Existing needs may still have no construction duration (legacy data).
                // New needs continue to require a duration in RoadWorkNeedDAO.Insert.
                if (roadWorkNeedFeature.properties.constructionDurationDays is < 0)
                {
                    _logger.LogWarning("The provided roadworkneed data has a negative constructionDurationDays attribute value.");
                    roadWorkNeedFeature.errorMessage = "SSP-23";
                    return Ok(roadWorkNeedFeature);
                }

                if (roadWorkNeedFeature.properties.overarchingMeasure &&
                        ((roadWorkNeedFeature.properties.desiredYearFrom == null
                            || roadWorkNeedFeature.properties.desiredYearFrom < DateTime.Now.Year) ||
                        (roadWorkNeedFeature.properties.desiredYearTo == null
                            || roadWorkNeedFeature.properties.desiredYearTo < DateTime.Now.Year)))
                {
                    _logger.LogWarning("The given desired year value of an updated roadwork need is invalid.");
                    roadWorkNeedFeature.errorMessage = "SSP-27";
                    return Ok(roadWorkNeedFeature);
                }

                Uri uri;
                bool isUri = Uri.TryCreate(roadWorkNeedFeature.properties.url, UriKind.Absolute, out uri);
                if (roadWorkNeedFeature.properties.url != "" && !isUri)
                {
                    _logger.LogWarning("URI of given roadwork need is not valid.");
                    roadWorkNeedFeature.errorMessage = "SSP-26";
                    return Ok(roadWorkNeedFeature);
                }

                if (roadWorkNeedFeature.properties.hasSpongeCityMeasures)
                {
                    if (roadWorkNeedFeature.properties.spongeCityMeasures == null ||
                        roadWorkNeedFeature.properties.spongeCityMeasures.Length == 0)
                    {
                        roadWorkNeedFeature.errorMessage = "SSP-38";
                        return roadWorkNeedFeature;
                    }

                    bool hasNonEmptyEntries = false;
                    for (int i = 0; i < roadWorkNeedFeature.properties.spongeCityMeasures.Length; i++)
                    {
                        if (roadWorkNeedFeature.properties.spongeCityMeasures[i] != null)
                            roadWorkNeedFeature.properties.spongeCityMeasures[i] =
                                roadWorkNeedFeature.properties.spongeCityMeasures[i].Trim();

                        if (roadWorkNeedFeature.properties.spongeCityMeasures[i] != String.Empty)
                            hasNonEmptyEntries = true;
                    }

                    if (!hasNonEmptyEntries)
                    {
                        roadWorkNeedFeature.errorMessage = "SSP-38";
                        return roadWorkNeedFeature;
                    }
                }

                if (roadWorkNeedFeature.properties.isMinorWork == true) // costs needs to be filled in for minor work any way
                {
                    if (roadWorkNeedFeature.properties.costs?.Length is null or 0)
                    {
                        _logger.LogWarning("One or more required cost estimation attribute value is missing for roadwork need of type minor work");
                        roadWorkNeedFeature.errorMessage = "SSP-100";
                        return Ok(roadWorkNeedFeature);
                    }

                    foreach (Costs cost in roadWorkNeedFeature.properties.costs)
                    {
                        // comment required for minor work
                        if (!RoadWorkNeedDAO.IsCostsValid(cost) || string.IsNullOrEmpty(cost.costsComment))
                        {
                            _logger.LogWarning("One or more required cost estrimation attribute values are missing for roadwork need is of type minor work");
                            roadWorkNeedFeature.errorMessage = "SSP-100";
                            return Ok(roadWorkNeedFeature);
                        }
                    }
                }
                else if (roadWorkNeedFeature.properties.orderer.organisationalUnit.isCivilEngineering)
                {
                    bool notValid = false;
                    if (roadWorkNeedFeature.properties.costs == null ||
                            roadWorkNeedFeature.properties.costs.Length == 0)
                        notValid = true;

                    if (!notValid)
                    {
                        foreach (Costs costs in roadWorkNeedFeature.properties.costs)
                        {
                            if (costs.projectType == null) costs.projectType = "";
                            if (costs.costsComment == null) costs.costsComment = "";

                            costs.projectType = costs.projectType.Trim().ToLower();
                            costs.costsComment = costs.costsComment.Trim();

                            if (!RoadWorkNeedDAO.IsCostsValid(costs))
                            {
                                notValid = true;
                                break;
                            }
                        }
                    }

                    if (notValid)
                    {
                        _logger.LogWarning("Roadwork need is from civil engineering but one or more required cost " +
                                "estrimation attribute values are missing.");
                        roadWorkNeedFeature.errorMessage = "SSP-40";
                        return Ok(roadWorkNeedFeature);
                    }
                }
                else
                {
                    roadWorkNeedFeature.properties.costs = null;
                }

                if (roadWorkNeedFeature.geometry == null ||
                        roadWorkNeedFeature.geometry.coordinates == null ||
                            roadWorkNeedFeature.geometry.coordinates.Length < 3)
                {
                    _logger.LogWarning("Roadworkneed has a geometry error.");
                    roadWorkNeedFeature = new RoadWorkNeedFeature();
                    roadWorkNeedFeature.errorMessage = "SSP-3";
                    return Ok(roadWorkNeedFeature);
                }

                Polygon roadWorkNeedPoly = roadWorkNeedFeature.geometry.getNtsPolygon();

                ConfigurationData configData = AppConfigController.getConfigurationFromDb(false);
                // only if project area is greater than min area size:
                if (roadWorkNeedPoly.Area <= configData.minAreaSize)
                {
                    _logger.LogWarning("Roadworkneed area is less than or equal " + configData.minAreaSize + "qm.");
                    roadWorkNeedFeature = new RoadWorkNeedFeature();
                    roadWorkNeedFeature.errorMessage = "SSP-8";
                    return Ok(roadWorkNeedFeature);
                }

                // only if project area is smaller than max area size:
                if (roadWorkNeedPoly.Area > configData.maxAreaSize)
                {
                    _logger.LogWarning("Roadworkneed area is greater than " + configData.maxAreaSize + "qm.");
                    roadWorkNeedFeature = new RoadWorkNeedFeature();
                    roadWorkNeedFeature.errorMessage = "SSP-16";
                    return Ok(roadWorkNeedFeature);
                }

                if (!roadWorkNeedPoly.IsSimple)
                {
                    _logger.LogWarning("Geometry of roadworkneed " + roadWorkNeedFeature.properties.uuid +
                            " does not fulfill the criteria of geometrical simplicity.");
                    roadWorkNeedFeature.errorMessage = "SSP-10";
                    return Ok(roadWorkNeedFeature);
                }

                if (!roadWorkNeedPoly.IsValid)
                {
                    _logger.LogWarning("Geometry of roadworkneed " + roadWorkNeedFeature.properties.uuid +
                            " does not fulfill the criteria of geometrical validity.");
                    roadWorkNeedFeature.errorMessage = "SSP-11";
                    return Ok(roadWorkNeedFeature);
                }

                User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);

                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {

                    pgConn.Open();

                    if (!User.IsInRole("administrator") && !User.IsInRole("territorymanager"))
                    {

                        NpgsqlCommand selectOrdererOfNeedComm = pgConn.CreateCommand();
                        selectOrdererOfNeedComm.CommandText = @"SELECT u.e_mail
                                    FROM ""wtb_ssp_roadworkneeds"" r
                                    LEFT JOIN ""wtb_ssp_users"" u ON r.orderer = u.uuid
                                    WHERE r.uuid=@uuid";
                        selectOrdererOfNeedComm.Parameters.AddWithValue("uuid", new Guid(roadWorkNeedFeature.properties.uuid));

                        string eMailOfOrderer = "";

                        using (NpgsqlDataReader reader = selectOrdererOfNeedComm.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                eMailOfOrderer = reader.IsDBNull(0) ? "" : reader.GetString(0);
                            }
                        }

                        string mailOfLoggedInUser = User.FindFirstValue(ClaimTypes.Email);

                        if (mailOfLoggedInUser != eMailOfOrderer)
                        {
                            _logger.LogWarning("User " + mailOfLoggedInUser + " has no right to edit " +
                                "roadwork need " + roadWorkNeedFeature.properties.uuid + " but tried " +
                                "to edit it.");
                            roadWorkNeedFeature.errorMessage = "SSP-14";
                            return Ok(roadWorkNeedFeature);
                        }

                    }

                    using (NpgsqlTransaction updateTransAction = pgConn.BeginTransaction())
                    {

                        NpgsqlCommand updateComm = pgConn.CreateCommand();
                        updateComm.CommandText = @"UPDATE ""wtb_ssp_roadworkneeds""
                                    SET name=@name, orderer=@orderer, last_modified=@last_modified, is_minor_work=@is_minor_work,
                                    finish_early_to=@finish_early_to, finish_optimum_to=@finish_optimum_to,
                                    finish_late_to=@finish_late_to, priority=@priority,
                                    description=@description, still_relevant=@still_relevant,
                                    section=@section, comment=@comment, decline=@decline,
                                    url=@url, private=@private, overarching_measure=@overarching_measure,
                                    desired_year_from=@desired_year_from, feedback_given=@feedback_given,
                                    desired_year_to=@desired_year_to, has_sponge_city_meas=@has_sponge_city_meas,
                                    is_sponge_1_1=@is_sponge_1_1, is_sponge_1_2=@is_sponge_1_2,
                                    is_sponge_1_3=@is_sponge_1_3, is_sponge_1_4=@is_sponge_1_4,
                                    is_sponge_1_5=@is_sponge_1_5, is_sponge_1_6=@is_sponge_1_6,
                                    is_sponge_1_7=@is_sponge_1_7, is_sponge_1_8=@is_sponge_1_8,
                                    is_sponge_2_1=@is_sponge_2_1, is_sponge_2_2=@is_sponge_2_2,
                                    is_sponge_2_3=@is_sponge_2_3, is_sponge_2_4=@is_sponge_2_4,
                                    is_sponge_2_5=@is_sponge_2_5, is_sponge_2_6=@is_sponge_2_6,
                                    is_sponge_2_7=@is_sponge_2_7, is_sponge_3_1=@is_sponge_3_1,
                                    is_sponge_3_2=@is_sponge_3_2, is_sponge_3_3=@is_sponge_3_3,
                                    is_sponge_4_1=@is_sponge_4_1, is_sponge_4_2=@is_sponge_4_2,
                                    is_sponge_5_1=@is_sponge_5_1, geom=@geom,
                                    construction_duration_days = @construction_duration_days, acquisition_planned = @acquisition_planned";

                        if (User.IsInRole("administrator") || User.IsInRole("territorymanager"))
                            updateComm.CommandText += ", note_of_area_man=@note_of_area_man";


                        updateComm.Parameters.AddWithValue("name", roadWorkNeedFeature.properties.name);
                        if (roadWorkNeedFeature.properties.orderer.uuid != "")
                        {
                            updateComm.Parameters.AddWithValue("orderer", new Guid(roadWorkNeedFeature.properties.orderer.uuid));
                        }
                        else
                        {
                            updateComm.Parameters.AddWithValue("orderer", DBNull.Value);
                        }
                        roadWorkNeedFeature.properties.lastModified = DateTime.Now;
                        updateComm.Parameters.AddWithValue("last_modified", roadWorkNeedFeature.properties.lastModified);
                        updateComm.Parameters.AddWithValue("finish_early_to", roadWorkNeedFeature.properties.finishEarlyTo);
                        updateComm.Parameters.AddWithValue("finish_optimum_to", roadWorkNeedFeature.properties.finishOptimumTo);
                        updateComm.Parameters.AddWithValue("finish_late_to", roadWorkNeedFeature.properties.finishLateTo);
                        updateComm.Parameters.AddWithValue("priority", roadWorkNeedFeature.properties.priority.code);
                        updateComm.Parameters.AddWithValue("description", roadWorkNeedFeature.properties.description);
                        updateComm.Parameters.AddWithValue("section", roadWorkNeedFeature.properties.section);
                        updateComm.Parameters.AddWithValue("comment", roadWorkNeedFeature.properties.comment);
                        updateComm.Parameters.AddWithValue("url", roadWorkNeedFeature.properties.url);
                        updateComm.Parameters.AddWithValue("private", roadWorkNeedFeature.properties.isPrivate);
                        updateComm.Parameters.AddWithValue("overarching_measure", roadWorkNeedFeature.properties.overarchingMeasure);
                        if (roadWorkNeedFeature.properties.desiredYearFrom != null)
                            updateComm.Parameters.AddWithValue("desired_year_from", roadWorkNeedFeature.properties.desiredYearFrom);
                        else
                            updateComm.Parameters.AddWithValue("desired_year_from", DBNull.Value);
                        if (roadWorkNeedFeature.properties.desiredYearTo != null)
                            updateComm.Parameters.AddWithValue("desired_year_to", roadWorkNeedFeature.properties.desiredYearTo);
                        else
                            updateComm.Parameters.AddWithValue("desired_year_to", DBNull.Value);

                        updateComm.Parameters.AddWithValue("has_sponge_city_meas", roadWorkNeedFeature.properties.hasSpongeCityMeasures);

                        updateComm.Parameters.AddWithValue("is_sponge_1_1", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.1"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_2", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.2"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_3", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.3"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_4", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.4"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_5", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.5"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_6", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.6"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_7", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.7"));
                        updateComm.Parameters.AddWithValue("is_sponge_1_8", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("1.8"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_1", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.1"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_2", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.2"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_3", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.3"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_4", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.4"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_5", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.5"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_6", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.6"));
                        updateComm.Parameters.AddWithValue("is_sponge_2_7", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("2.7"));
                        updateComm.Parameters.AddWithValue("is_sponge_3_1", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("3.1"));
                        updateComm.Parameters.AddWithValue("is_sponge_3_2", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("3.2"));
                        updateComm.Parameters.AddWithValue("is_sponge_3_3", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("3.3"));
                        updateComm.Parameters.AddWithValue("is_sponge_4_1", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("4.1"));
                        updateComm.Parameters.AddWithValue("is_sponge_4_2", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("4.2"));
                        updateComm.Parameters.AddWithValue("is_sponge_5_1", roadWorkNeedFeature.properties.spongeCityMeasures.Contains("5.1"));
                        updateComm.Parameters.AddWithValue("still_relevant", roadWorkNeedFeature.properties.stillRelevant != null ? roadWorkNeedFeature.properties.stillRelevant : DBNull.Value);
                        updateComm.Parameters.AddWithValue("feedback_given", roadWorkNeedFeature.properties.feedbackGiven != null ? roadWorkNeedFeature.properties.feedbackGiven : DBNull.Value);
                        updateComm.Parameters.AddWithValue("decline", roadWorkNeedFeature.properties.decline != null ? roadWorkNeedFeature.properties.decline : DBNull.Value);
                        updateComm.Parameters.AddWithValue("geom", roadWorkNeedPoly);
                        updateComm.Parameters.AddWithValue("note_of_area_man", roadWorkNeedFeature.properties.noteOfAreaManager);

                        updateComm.Parameters.AddWithValue("@construction_duration_days", NpgsqlTypes.NpgsqlDbType.Integer,
                            HelperFunctions.ToDbValue(roadWorkNeedFeature.properties.constructionDurationDays));
                        updateComm.Parameters.AddWithValue("@acquisition_planned", HelperFunctions.ToDbValue(roadWorkNeedFeature.properties.acquisitionPlanned));

                        updateComm.Parameters.AddWithValue("is_minor_work", HelperFunctions.ToDbValue(roadWorkNeedFeature.properties.isMinorWork)); // minor work (Kleinmassnahmen)

                        string activityRelationType = "";
                        if (roadWorkNeedFeature.properties.activityRelationType != null)
                        {
                            activityRelationType = roadWorkNeedFeature.properties.activityRelationType.Trim();
                        }

                        if (activityRelationType == "assignedneed" && roadWorkNeedFeature.properties.roadWorkActivityUuid != "")
                        {
                            updateComm.CommandText += ", status=(SELECT status FROM wtb_ssp_roadworkactivities WHERE uuid = @uuid_roadwork_activity)";
                            updateComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkNeedFeature.properties.roadWorkActivityUuid));
                        }

                        updateComm.CommandText += " WHERE uuid=@uuid";
                        updateComm.Parameters.AddWithValue("uuid", new Guid(roadWorkNeedFeature.properties.uuid));

                        // Allow NULL only if the stored value is still NULL. Check atomically
                        // in the UPDATE so a stale request cannot clear a duration saved meanwhile.
                        bool durationMissing = roadWorkNeedFeature.properties.constructionDurationDays is null;
                        if (durationMissing)
                            updateComm.CommandText += " AND construction_duration_days IS NULL";

                        if (updateComm.ExecuteNonQuery() == 0 && durationMissing)
                        {
                            _logger.LogWarning("Cannot update roadwork need {Uuid} without constructionDurationDays: the need does not exist or a duration is already stored.",
                                roadWorkNeedFeature.properties.uuid);
                            roadWorkNeedFeature.errorMessage = "SSP-23";
                            return Ok(roadWorkNeedFeature);
                        }

                        NpgsqlCommand selectCommand = pgConn.CreateCommand();
                        selectCommand.CommandText = @"SELECT uuid_roadwork_activity
                                FROM ""wtb_ssp_activities_to_needs""
                                WHERE uuid_roadwork_need=@uuid
                                AND activityrelationtype='assignedneed'";
                        selectCommand.Parameters.AddWithValue("uuid", new Guid(roadWorkNeedFeature.properties.uuid));

                        string affectedActivityUuid = "";

                        using (NpgsqlDataReader reader = selectCommand.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                affectedActivityUuid = reader.IsDBNull(0) ? "" : reader.GetGuid(0).ToString();
                            }
                        }

                        if (roadWorkNeedFeature.properties.roadWorkActivityUuid != "")
                        {

                            if (activityRelationType != "assignedneed" ||
                                    roadWorkNeedFeature.properties.roadWorkActivityUuid != affectedActivityUuid)
                            {

                                int assignedNeedsCount = _countAssignedNeeds(affectedActivityUuid, pgConn);
                                if (assignedNeedsCount == 1)
                                {
                                    _logger.LogWarning("The roadwork need cannot be removed as assigned need since it is the last need of the roadwork activity " + affectedActivityUuid);
                                    roadWorkNeedFeature.errorMessage = "SSP-29";
                                    return Ok(roadWorkNeedFeature);
                                }
                            }

                            if (roadWorkNeedFeature.properties.isPrimary == true)
                            {

                                
                                    NpgsqlCommand checkIsPrimary = pgConn.CreateCommand();
                                    checkIsPrimary.CommandText = @"SELECT is_primary FROM ""wtb_ssp_activities_to_needs"" 
                                                                WHERE uuid_roadwork_need=@uuid_roadwork_need
                                                                AND uuid_roadwork_activity=@uuid_roadwork_activity";
                                    checkIsPrimary.Parameters.AddWithValue("uuid_roadwork_need", new Guid(roadWorkNeedFeature.properties.uuid));
                                    checkIsPrimary.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkNeedFeature.properties.roadWorkActivityUuid));
                                    object result = checkIsPrimary.ExecuteScalar();


                                    if (result != null && result != DBNull.Value && result is bool previousIsPrimary && previousIsPrimary == false)
                                    {
                                        NpgsqlCommand updateActivityDates = pgConn.CreateCommand();
                                        updateActivityDates.CommandText = @"UPDATE ""wtb_ssp_roadworkactivities""
                                                                                SET date_from = @date_from,
                                                                                    date_optimum = @date_optimum,
                                                                                    date_to = @date_to,
                                                                                    is_minor_work = @is_minor_work
                                                                                WHERE uuid = @uuid";
                                        updateActivityDates.Parameters.AddWithValue("uuid", new Guid(roadWorkNeedFeature.properties.roadWorkActivityUuid));
                                        updateActivityDates.Parameters.AddWithValue("date_from", roadWorkNeedFeature.properties.finishEarlyTo);
                                        updateActivityDates.Parameters.AddWithValue("date_optimum", roadWorkNeedFeature.properties.finishOptimumTo);
                                        updateActivityDates.Parameters.AddWithValue("date_to", roadWorkNeedFeature.properties.finishLateTo);
                                        updateActivityDates.Parameters.AddWithValue("is_minor_work", roadWorkNeedFeature.properties.isMinorWork);
                                        
                                        updateActivityDates.ExecuteNonQuery();
                                    }
                             
                            }


                            NpgsqlCommand deleteComm = pgConn.CreateCommand();
                            if (affectedActivityUuid != null && affectedActivityUuid != "")
                            {
                                deleteComm.CommandText = @"DELETE FROM ""wtb_ssp_activities_to_needs""
                                    WHERE uuid_roadwork_need=@uuid_roadwork_need
                                        AND uuid_roadwork_activity=@uuid_roadwork_activity";
                                deleteComm.Parameters.AddWithValue("uuid_roadwork_need", new Guid(roadWorkNeedFeature.properties.uuid));
                                deleteComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(affectedActivityUuid));
                                deleteComm.ExecuteNonQuery();
                            }

                            deleteComm.CommandText = @"DELETE FROM ""wtb_ssp_activities_to_needs""
                                    WHERE uuid_roadwork_need=@uuid_roadwork_need
                                        AND activityrelationtype='assignedneed'";
                            deleteComm.Parameters.AddWithValue("uuid_roadwork_need", new Guid(roadWorkNeedFeature.properties.uuid));
                            deleteComm.ExecuteNonQuery();

                            if (activityRelationType != "")
                            {
                                // Append the added need to the commentary of the activity.
                                // Same is performed on the frontend to:
                                // - have the same on the UI and DB
                                // - no need to press the save botton (in non active tab) on UI because user might not be aware of this situation
                                var additionalComment = $"{roadWorkNeedFeature.properties.orderer?.organisationalUnit?.abbreviation}: {roadWorkNeedFeature.properties.description}";
                                AppendActivityComment(pgConn, roadWorkNeedFeature.properties.roadWorkActivityUuid, additionalComment);

                                NpgsqlCommand insertComm = pgConn.CreateCommand();
                                insertComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_to_needs""
                                        (uuid, uuid_roadwork_need, uuid_roadwork_activity, activityrelationtype,
                                        is_primary)
                                        VALUES(@uuid, @uuid_roadwork_need, @uuid_roadwork_activity,
                                        @activityrelationtype, @is_primary)";
                                insertComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                                insertComm.Parameters.AddWithValue("uuid_roadwork_need", new Guid(roadWorkNeedFeature.properties.uuid));
                                insertComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkNeedFeature.properties.roadWorkActivityUuid));
                                insertComm.Parameters.AddWithValue("activityrelationtype", activityRelationType);
                                insertComm.Parameters.AddWithValue("is_primary", roadWorkNeedFeature.properties.isPrimary != null ? roadWorkNeedFeature.properties.isPrimary : false);
                                insertComm.ExecuteNonQuery();                            

                                NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                                insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                                insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                                insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkNeedFeature.properties.roadWorkActivityUuid));
                                insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                                insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                                string whatText = "Das Baubedürfnis '" + roadWorkNeedFeature.properties.name +
                                                    "' wurde neu zugewiesen. Die neue Zuweisung ist: ";
                                if (activityRelationType == "assignedneed")
                                {
                                    whatText += "Zugewiesenes Bedürfnis";
                                }
                                else if (activityRelationType == "registeredneed")
                                {
                                    whatText += "Angemeldetes Bedürfnis";
                                }
                                insertHistoryComm.Parameters.AddWithValue("what", whatText);

                                insertHistoryComm.ExecuteNonQuery();
                            }

                        }

                        if (roadWorkNeedFeature.properties.costs != null)
                        {
                            NpgsqlCommand deleteCostsComm = pgConn.CreateCommand();
                            deleteCostsComm.CommandText = @"DELETE FROM ""wtb_ssp_costs""
                                        WHERE roadworkneed=@roadworkneed";
                            deleteCostsComm.Parameters.AddWithValue("roadworkneed", new Guid(roadWorkNeedFeature.properties.uuid));
                            deleteCostsComm.ExecuteNonQuery();

                            foreach (Costs costs in roadWorkNeedFeature.properties.costs)
                            {
                                if (costs != null && costs.uuid != null)
                                    costs.uuid = costs.uuid.Trim().ToLower();

                                if (costs != null && costs.uuid != null
                                        && costs.uuid != String.Empty)
                                {
                                    if (costs.projectType != null) costs.projectType = costs.projectType.Trim().ToLower();
                                    if (costs.costsComment != null) costs.costsComment = costs.costsComment.Trim();

                                    NpgsqlCommand insertCostsComm = pgConn.CreateCommand();
                                    insertCostsComm.CommandText = @"INSERT INTO ""wtb_ssp_costs""
                                        (uuid, roadworkneed, costs,
                                        project_type, costs_comment, erp_number)
                                        VALUES (@uuid, @roadworkneed, @costs,
                                        @project_type, @costs_comment, @erp_number)";
                                    insertCostsComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                                    insertCostsComm.Parameters.AddWithValue("roadworkneed", new Guid(roadWorkNeedFeature.properties.uuid));
                                    insertCostsComm.Parameters.AddWithValue("costs", costs.costs != null ? costs.costs : DBNull.Value);
                                    insertCostsComm.Parameters.AddWithValue("project_type", costs.projectType != null ? costs.projectType : DBNull.Value);
                                    insertCostsComm.Parameters.AddWithValue("costs_comment", costs.costsComment != null ? costs.costsComment : DBNull.Value);
                                    insertCostsComm.Parameters.AddWithValue("erp_number", costs.erpNumber != null ? costs.erpNumber : DBNull.Value);
                                    insertCostsComm.ExecuteNonQuery();
                                }
                            }
                        }

                        // Insert or update additional parameters
                        RoadWorkApprovals roadWorkApprovals = roadWorkNeedFeature.properties.approvals;
                        roadWorkApprovals.uuidRoadworkNeed = roadWorkNeedFeature.properties.uuid;
                        using (NpgsqlCommand command = RoadWorkApprovalsMapper.CreateInsertOrUpdateCommand(pgConn, roadWorkApprovals))
                        {
                            command.ExecuteNonQuery();
                        }

                        updateTransAction.Commit();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex.Message);
                roadWorkNeedFeature = new RoadWorkNeedFeature();
                roadWorkNeedFeature.errorMessage = "SSP-3";
                return Ok(roadWorkNeedFeature);
            }

            return Ok(roadWorkNeedFeature);
        }

        private void AppendActivityComment(NpgsqlConnection pgConn, string activityUuid, string additionalComment)
        {
            NpgsqlCommand updateActivityDates = pgConn.CreateCommand();
            updateActivityDates.CommandText = @"UPDATE ""wtb_ssp_roadworkactivities""
                SET comment =
                    COALESCE(comment, '') ||
                    CASE WHEN COALESCE(comment, '') <> '' THEN E'\n' ELSE '' END ||
                    @additional_comment                                           
                WHERE uuid = @uuid";
            updateActivityDates.Parameters.AddWithValue("uuid", new Guid(activityUuid));
            updateActivityDates.Parameters.AddWithValue("additional_comment", additionalComment);
            updateActivityDates.ExecuteNonQuery();
        }

        // DELETE /roadworkneed?uuid=...&releaseonly=true
        [HttpDelete]
        [Authorize(Roles = "orderer,territorymanager,administrator")]
        public ActionResult<ErrorMessage> DeleteNeed(string uuid, bool releaseOnly = false)
        {
            ErrorMessage errorResult = new ErrorMessage();

            if (uuid == null)
            {
                _logger.LogWarning("No uuid provided by user in delete roadwork need process. " +
                            "Thus process is canceled, no roadwork need is deleted.");
                errorResult.errorMessage = "SSP-15";
                return Ok(errorResult);
            }

            uuid = uuid.ToLower().Trim();

            if (uuid == "")
            {
                _logger.LogWarning("No uuid provided by user in delete roadwork need process. " +
                            "Thus process is canceled, no roadwork need is deleted.");
                errorResult.errorMessage = "SSP-15";
                return Ok(errorResult);
            }

            User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);

            try
            {
                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {
                    pgConn.Open();

                    if (!User.IsInRole("administrator") && !User.IsInRole("territorymanager"))
                    {

                        NpgsqlCommand selectOrdererOfNeedComm = pgConn.CreateCommand();
                        selectOrdererOfNeedComm.CommandText = @"SELECT u.e_mail
                                    FROM ""wtb_ssp_roadworkneeds"" r
                                    LEFT JOIN ""wtb_ssp_users"" u ON r.orderer = u.uuid
                                    WHERE r.uuid=@uuid";
                        selectOrdererOfNeedComm.Parameters.AddWithValue("uuid", new Guid(uuid));

                        string eMailOfOrderer = "";

                        using (NpgsqlDataReader reader = selectOrdererOfNeedComm.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                eMailOfOrderer = reader.IsDBNull(0) ? "" : reader.GetString(0);
                            }
                        }

                        string mailOfLoggedInUser = User.FindFirstValue(ClaimTypes.Email);

                        if (mailOfLoggedInUser != eMailOfOrderer)
                        {
                            _logger.LogWarning("User " + mailOfLoggedInUser + " has no right to delete " +
                                "roadwork need " + uuid + " but tried " +
                                "to delete it.");
                            errorResult.errorMessage = "SSP-14";
                            return Ok(errorResult);
                        }

                    }

                    NpgsqlCommand selectCommand = pgConn.CreateCommand();
                    selectCommand.CommandText = @"SELECT uuid_roadwork_activity
                                FROM ""wtb_ssp_activities_to_needs""
                                WHERE uuid_roadwork_need=@uuid
                                AND activityrelationtype='assignedneed'";
                    selectCommand.Parameters.AddWithValue("uuid", new Guid(uuid));

                    string affectedActivityUuid = "";

                    using (NpgsqlDataReader reader = selectCommand.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            affectedActivityUuid = reader.IsDBNull(0) ? "" : reader.GetGuid(0).ToString();
                        }
                    }

                    int assignedNeedsCount = _countAssignedNeeds(affectedActivityUuid, pgConn);
                    if (assignedNeedsCount == 1)
                    {
                        _logger.LogWarning("The roadwork need cannot be deleted since it is the last need of the roadwork activity " + affectedActivityUuid);
                        errorResult.errorMessage = "SSP-29";
                        return Ok(errorResult);
                    }

                    NpgsqlCommand deleteRelationComm = pgConn.CreateCommand();
                    deleteRelationComm.CommandText = @"DELETE FROM ""wtb_ssp_activities_to_needs""
                                WHERE uuid_roadwork_need=@uuid";
                    deleteRelationComm.Parameters.AddWithValue("uuid", new Guid(uuid));

                    using NpgsqlTransaction trans = pgConn.BeginTransaction();

                    deleteRelationComm.ExecuteNonQuery();

                    if (!releaseOnly)
                    {
                        NpgsqlCommand deleteDocumentsComm = pgConn.CreateCommand();
                        deleteDocumentsComm = pgConn.CreateCommand();
                        deleteDocumentsComm.CommandText = @"DELETE FROM ""wtb_ssp_documents""
                                WHERE roadworkneed=@uuid";
                        deleteDocumentsComm.Parameters.AddWithValue("uuid", new Guid(uuid));
                        deleteDocumentsComm.ExecuteNonQuery();

                        NpgsqlCommand deleteCostsComm = pgConn.CreateCommand();
                        deleteCostsComm = pgConn.CreateCommand();
                        deleteCostsComm.CommandText = @"DELETE FROM ""wtb_ssp_costs""
                                WHERE roadworkneed=@uuid";
                        deleteCostsComm.Parameters.AddWithValue("uuid", new Guid(uuid));
                        deleteCostsComm.ExecuteNonQuery();
                    }

                    NpgsqlCommand changeNeedComm = pgConn.CreateCommand();
                    if (releaseOnly)
                    {
                        changeNeedComm.CommandText = @"UPDATE ""wtb_ssp_roadworkneeds""
                                SET status='requirement'
                                WHERE uuid=@uuid";
                    }
                    else
                    {
                        changeNeedComm.CommandText = @"DELETE FROM ""wtb_ssp_roadworkneeds""
                                WHERE uuid=@uuid";
                    }
                    changeNeedComm.Parameters.AddWithValue("uuid", new Guid(uuid));
                    changeNeedComm.ExecuteNonQuery();

                    if (affectedActivityUuid != String.Empty)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(affectedActivityUuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Das Baubedürfnis '" + uuid +
                                            "' wurde von dieser Massnahme entfernt.";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);

                        insertHistoryComm.ExecuteNonQuery();
                    }

                    trans.Commit();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex.Message);
                errorResult.errorMessage = "SSP-3";
                return Ok(errorResult);
            }

            return Ok();

        }

        private int _countAssignedNeeds(string affectedActivityUuid, NpgsqlConnection pgConn)
        {
            int result = 0;
            if (affectedActivityUuid != String.Empty)
            {
                NpgsqlCommand selectCountAssignedNeedsComm = pgConn.CreateCommand();
                selectCountAssignedNeedsComm.CommandText = @"SELECT count(*) FROM ""wtb_ssp_activities_to_needs""
                                                        WHERE uuid_roadwork_activity=@uuid_roadwork_activity
                                                        AND activityrelationtype='assignedneed'";
                selectCountAssignedNeedsComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(affectedActivityUuid));

                using (NpgsqlDataReader reader = selectCountAssignedNeedsComm.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        result = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                    }
                }

            }
            return result;
        }

        private NpgsqlCommand _CreatePreparedStatementForGetCosts(string roadWorkNeedUuid,
                NpgsqlConnection pgConn)
        {
            NpgsqlCommand selectCostsComm = pgConn.CreateCommand();
            selectCostsComm.CommandText = @"SELECT uuid, costs,
                        project_type, costs_comment, erp_number
                        FROM ""wtb_ssp_costs""
                        WHERE roadworkneed=@roadworkneed";
            selectCostsComm.Parameters.AddWithValue("roadworkneed", new Guid(roadWorkNeedUuid));
            return selectCostsComm;
        }

    }
}