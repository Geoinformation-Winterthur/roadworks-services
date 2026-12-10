using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetTopologySuite.Geometries;
using Npgsql;
using roadwork_portal_service.Configuration;
using roadwork_portal_service.Helper;
using roadwork_portal_service.Extensions;
using roadwork_portal_service.Mappers;
using roadwork_portal_service.Model;

namespace roadwork_portal_service.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class RoadWorkActivityController : ControllerBase
    {
        private readonly ILogger<RoadWorkActivityController> _logger;
        private IConfiguration Configuration { get; }

        public RoadWorkActivityController(ILogger<RoadWorkActivityController> logger,
                        IConfiguration configuration)
        {
            _logger = logger;
            this.Configuration = configuration;
        }

        // GET roadworkactivity/
        [HttpGet]
        [Authorize(Roles = "view,orderer,trafficmanager,territorymanager,administrator")]
        public async Task<IEnumerable<RoadWorkActivityFeature>> GetActivities(string? uuid = "",
            string? status = "", bool summary = false, bool? isMinorWork = null, bool analysis = false)
        {
            // Expose the running API build to distinguish rebuilt binaries from stale processes.
            Response.Headers["X-WiKIS-API-Version"] = "14";
            List<RoadWorkActivityFeature> projectsFromDb = new List<RoadWorkActivityFeature>();
            // get data of current user from database:
            using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
            {
                pgConn.Open();
                NpgsqlCommand selectComm = pgConn.CreateCommand();
                selectComm.CommandText = @"SELECT r.uuid, r.name, r.is_minor_work,
                        r.projectmanager, pm.first_name AS pm_first_name, pm.last_name AS pm_last_name, r.traffic_agent,
                        lead.realization_lead_name, imported_orgs.imported_initiator, imported_orgs.imported_participants,
                        ta.first_name AS ta_first_name, ta.last_name AS ta_last_name, description, created, last_modified, r.date_from, r.date_to,
                        r.costs, r.costs_type, r.status, r.in_internet,
                        r.billing_address1, r.billing_address2, r.investment_no, r.pdb_fid,
                        r.strabako_no, r.date_sks, r.date_kap, r.date_oks, r.date_gl_tba,
                        r.comment, r.session_comment_1, r.session_comment_2, r.session_comment_3, r.section, r.type, r.projecttype, r.projectkind, r.working_title, r.implementation_by_third,
                        r.overarching_measure, r.desired_year_from, r.desired_year_to, r.start_of_construction,
                        r.end_of_construction, r.consult_due, r.project_no, 
                        r.roadworkactivity_no, 
                        r.private, r.date_accept,
                        r.date_guarantee, r.is_study, r.date_study_start, r.date_study_end,
                        r.is_particip,
                        r.date_particip_start, r.date_particip_end, r.is_plan_circ,
                        r.date_plan_circ_start, r.date_plan_circ_end, r.date_consult_start1, r.date_consult_end1,
                        r.date_consult_start2, r.date_consult_end2, r.date_consult_close, r.date_report_start,
                        r.date_report_end, r.date_report_close, r.is_aggloprog, r.is_traffic_regulation_required, r.date_optimum,
                        r.url,
                        r.project_study_approved, r.date_prestudy_work_end, r.study_approved, r.date_sks_real,
                        r.date_kap_real, r.date_oks_real, r.date_gl_tba_real,
                        r.date_start_inconsult1, r.date_start_verified1, r.date_start_inconsult2, r.date_start_verified2, r.date_start_reporting,
                        r.date_start_suspended, r.status_before_suspended, r.comment_start_suspended,
                        r.date_start_coordinated, r.oks_active, r.oks_active_last_modified,
                        r.costs_last_modified, r.costs_last_modified_by,
                        r.planned_tasks, r.constraints_dependencies, r.acquisition_planned,
                        -- Aggloprogramm
                        r.part_of_aggloprogram, r.aggloprogram_link, r.aggloprogram_generation_text AS aggloprogram_generation, r.aggloprogram_measure_number, r.aggloprogram_are_code,
                        r.aggloprogram_are_description, r.aggloprogram_due_date, r.aggloprogram_cost_total,
                        r.aggloprogram_cost_canton, r.aggloprogram_comment,
                        -- Prestudy
                        r.prestudy, r.prestudy_sks, r.prestudy_duration, r.prestudy_contractor,
                        r.prestudy_detail, r.prestudy_vk_er_confirmed, r.date_prestudy_vk_er_confirmed, r.prestudy_vk_er_number,
                        -- Affected entities
                        r.bus_stops_shelters_affected, r.structures_affected, r.roadDrainage_affected,
                        r.houseConnections_affected, r.wasteFacilities_affected, r.technical_installations_affected,
                        r.trees_affected, r.street_furniture_affected, r.urban_climate_affected, r.subject_to_depaving,
                        r.pedestrians_cycling_affected, r.disability_equality_affected,
                        -- Private entities
                        r.private_entity_affected, r.private_entity_extent, r.private_entity_requirements,
                        r.private_entity_acquisition, r.private_entity_is_initiator,
                        -- Provis (Abacus)
                        r.erp_number,
                        -- Ressources
                        r.staff_resources_apr_confirmed, r.date_staff_resources_apr_confirmed,
                        r.cost_estimate_apr_confirmed, r.date_cost_estimate_apr_confirmed,
                        -- Engineering contract
                        r.core_drilling_contracted, r.date_core_drilling_contracted,
                        r.quotes_requested, r.date_quotes_requested,
                        r.quotes_reviewed, r.date_quotes_reviewed, 
                        r.afm_checked, r.date_afm_checked,
                        -- Approval and filing
                        r.pre_reviewed_by_cf, r.date_pre_reviewed_by_cf, r.pre_reviewed_by_rd, r.date_pre_reviewed_by_rd, r.formally_approved,
                        r.date_formally_approved, r.filed_in_fabasoft, r.date_filed_in_fabasoft, r.gis_updated, r.date_gis_updated,
                        -- Dates
                        r.date_design_assignment_issued, r.date_apr_design_completion, r.date_apr_construction_completion,
                        r.date_prepare_edc_start,
                        r.date_prepare_edc_end, r.date_handover_to_apk, r.date_handover_to_apr,
                        r.date_request_design_budget, r.date_project_approval_start, r.date_project_approval_end, 
                        r.date_construction_budget_approval_start, r.date_construction_budget_approval_end, r.date_submission_start,
                        r.date_submission_end, r.date_start_of_construction_real, r.date_end_of_construction_real,
                        r.date_final_pavement_start, r.date_final_pavement_end, r.date_project_budget_finalized,
                        r.road_condition, r.road_condition_date, r.road_condition_comment,
                        -- User
                        cm.first_name AS cm_first_name, cm.last_name AS cm_last_name,
                        r.date_sks_planned, r.sks_no, r.sks_history::text AS sks_history, r.geom,
                        appr.uuid as uuid_approvals, appr.uuid_roadwork_need, appr.uuid_roadwork_activity,
                        appr.approval_required,
                        appr.strg_approval_required, appr.bafu_approval_required, appr.lsv_approval_required,
                        appr.ssv_approval_required, appr.wwg_approval_required, appr.eri_approval_required,
                        appr.pbg_approval_required, appr.ebg_approval_required, appr.awel_approval_required,
                        appr.esti_approval_required, appr.other_approval_required, appr.other_approval_details
                    FROM ""wtb_ssp_roadworkactivities"" r
                    LEFT JOIN ""wtb_ssp_users"" pm ON r.projectmanager = pm.uuid
                    LEFT JOIN (
                        SELECT ar.uuid_roadwork_activity,
                            STRING_AGG(DISTINCT COALESCE(NULLIF(BTRIM(CONCAT_WS(' ', usr.first_name, usr.last_name)), ''), NULLIF(BTRIM(ar.person_name), '')),
                                ' | ' ORDER BY COALESCE(NULLIF(BTRIM(CONCAT_WS(' ', usr.first_name, usr.last_name)), ''), NULLIF(BTRIM(ar.person_name), ''))) AS realization_lead_name
                        FROM ""wtb_ssp_activity_responsibilities"" ar
                        LEFT JOIN ""wtb_ssp_users"" usr ON usr.uuid = ar.uuid_user
                        WHERE ar.responsibility_type = 'ProjectLead'
                        GROUP BY ar.uuid_roadwork_activity
                    ) lead ON lead.uuid_roadwork_activity = r.uuid
                    LEFT JOIN LATERAL (
                        SELECT MAX(o.abbreviation) FILTER (WHERE x.role = 'Initiator') AS imported_initiator,
                               ARRAY_AGG(DISTINCT o.abbreviation ORDER BY o.abbreviation) FILTER (WHERE x.role = 'Participant') AS imported_participants
                        FROM ""wtb_ssp_activity_organisations"" x
                        JOIN ""wtb_ssp_organisationalunits"" o ON o.uuid = x.uuid_organisationalunit
                        WHERE x.uuid_roadwork_activity = r.uuid AND x.source = 'Excel'
                    ) imported_orgs ON true
                    LEFT JOIN ""wtb_ssp_users"" ta ON r.traffic_agent = ta.uuid
                    LEFT JOIN ""wtb_ssp_users"" cm ON r.costs_last_modified_by = cm.uuid
                    LEFT JOIN ""wtb_ssp_roadwork_approvals"" appr ON r.uuid = appr.uuid_roadwork_activity";

                if (analysis)
                {
                    // Only extend the analysis list; ordinary requests retain their existing query.
                    var extra = @", (SELECT ARRAY[m.name::text, BTRIM(CONCAT_WS(' ', gm.first_name, gm.last_name))] FROM ""wtb_ssp_managementareas"" m
                            LEFT JOIN ""wtb_ssp_users"" gm ON m.manager = gm.uuid
                            WHERE ST_Intersects(r.geom, m.geom)
                              AND ST_Area(ST_Intersection(r.geom, m.geom)) > 0
                            ORDER BY ST_Area(ST_Intersection(r.geom, m.geom)) DESC, m.uuid LIMIT 1) AS analysis_management_area";
                    if (User.IsInRole("administrator") || User.IsInRole("territorymanager"))
                        extra += @", (SELECT ARRAY_AGG(DISTINCT entry ORDER BY entry) FROM (
                            SELECT NULLIF(CONCAT_WS(' / ', NULLIF(CASE WHEN ar.responsibility_type = 'ProjectLead' THEN 'Lead Realisierung' ELSE COALESCE(NULLIF(ar.phase::text, ''), 'Phasenverantwortung') END, ''),
                                NULLIF(o.abbreviation, ''), COALESCE(NULLIF(BTRIM(CONCAT_WS(' ', u.first_name, u.last_name)), ''), NULLIF(BTRIM(ar.person_name), ''))), '') AS entry
                            FROM ""wtb_ssp_activity_responsibilities"" ar
                            LEFT JOIN ""wtb_ssp_organisationalunits"" o ON o.uuid = ar.uuid_organisationalunit
                            LEFT JOIN ""wtb_ssp_users"" u ON u.uuid = ar.uuid_user
                            WHERE ar.uuid_roadwork_activity = r.uuid
                              AND (o.uuid IS NOT NULL OR u.uuid IS NOT NULL OR NULLIF(BTRIM(ar.person_name), '') IS NOT NULL)
                        ) entries WHERE entry IS NOT NULL) AS analysis_responsibilities";
                    selectComm.CommandText = selectComm.CommandText.Replace(@"FROM ""wtb_ssp_roadworkactivities"" r", extra + @" FROM ""wtb_ssp_roadworkactivities"" r");
                }

                if (!string.IsNullOrWhiteSpace(uuid))
                {
                    uuid = uuid.Trim().ToLower();
                    selectComm.CommandText += " WHERE r.uuid=@uuid";
                    selectComm.Parameters.AddWithValue("uuid", new Guid(uuid));
                }
                else
                {
                    var whereClauses = new List<string>();

                    // Add is minor work (Kleinmassnahme) condition
                    if (isMinorWork != null)
                    {
                        whereClauses.Add("r.is_minor_work = @is_minor_work");
                        selectComm.Parameters.AddWithValue("is_minor_work", isMinorWork);
                    }

                    // Add the status condition
                    if (!string.IsNullOrWhiteSpace(status))
                    {
                        string[] statusArray = status.Split(",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(elem => elem.ToLower())
                            .ToArray();

                        whereClauses.Add("r.status = ANY (:status)");
                        selectComm.Parameters.AddWithValue("status", statusArray);
                    }

                    if (whereClauses.Any())
                    {
                        selectComm.CommandText += $" WHERE {string.Join(" AND ", whereClauses)}";
                    }
                }

                using (NpgsqlDataReader reader = await selectComm.ExecuteReaderAsync())
                {
                    RoadWorkActivityFeature projectFeatureFromDb;
                    while (reader.Read())
                    {
                        projectFeatureFromDb = new RoadWorkActivityFeature();
                        projectFeatureFromDb.properties.approvals = RoadWorkApprovalsMapper.FromReader(reader);
                        projectFeatureFromDb.properties = RoadWorkActivityMapper.FromReader(reader, projectFeatureFromDb.properties);
                        if (analysis)
                        {
                            projectFeatureFromDb.properties.analysisDataIncluded = true;
                            var areaOrdinal = reader.GetOrdinal("analysis_management_area");
                            if (!reader.IsDBNull(areaOrdinal))
                            {
                                var area = reader.GetFieldValue<string[]>(areaOrdinal);
                                projectFeatureFromDb.properties.analysisManagementArea = area[0];
                                projectFeatureFromDb.properties.analysisManagementManager = string.IsNullOrWhiteSpace(area[1]) ? null : area[1];
                            }
                            if (User.IsInRole("administrator") || User.IsInRole("territorymanager"))
                            {
                                projectFeatureFromDb.properties.analysisResponsibilities = reader.IsDBNull(reader.GetOrdinal("analysis_responsibilities")) ? Array.Empty<string>() : reader.GetFieldValue<string[]>(reader.GetOrdinal("analysis_responsibilities"));
                                projectFeatureFromDb.properties.analysisResponsibilitiesStatus = "available";
                            }
                            else
                            {
                                projectFeatureFromDb.properties.analysisResponsibilitiesStatus = "forbidden";
                            }
                        }

                        projectFeatureFromDb.properties.uuid = reader.IsDBNull(reader.GetOrdinal("uuid"))
                            ? ""
                            : reader.GetGuid(reader.GetOrdinal("uuid")).ToString();

                        projectFeatureFromDb.properties.name = reader.IsDBNull(reader.GetOrdinal("name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("name"));

                        User projectManager = new User();
                        projectManager.uuid = reader.IsDBNull(reader.GetOrdinal("projectmanager"))
                            ? ""
                            : reader.GetGuid(reader.GetOrdinal("projectmanager")).ToString();
                        projectManager.firstName = reader.IsDBNull(reader.GetOrdinal("pm_first_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("pm_first_name"));
                        projectManager.lastName = reader.IsDBNull(reader.GetOrdinal("pm_last_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("pm_last_name"));
                        projectFeatureFromDb.properties.projectManager = projectManager;
                        projectFeatureFromDb.properties.realizationLeadName = reader.IsDBNull(reader.GetOrdinal("realization_lead_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("realization_lead_name"));

                        // Historical organisation links are display-only; do not use them for permissions.
                        projectFeatureFromDb.properties.importedInitiatorOrganisation = reader.IsDBNull(reader.GetOrdinal("imported_initiator"))
                            ? "" : reader.GetString(reader.GetOrdinal("imported_initiator"));
                        projectFeatureFromDb.properties.importedParticipantOrganisations = reader.IsDBNull(reader.GetOrdinal("imported_participants"))
                            ? Array.Empty<string>() : reader.GetFieldValue<string[]>(reader.GetOrdinal("imported_participants"));

                        User trafficAgent = new User();
                        trafficAgent.uuid = reader.IsDBNull(reader.GetOrdinal("traffic_agent"))
                            ? ""
                            : reader.GetGuid(reader.GetOrdinal("traffic_agent")).ToString();
                        trafficAgent.firstName = reader.IsDBNull(reader.GetOrdinal("ta_first_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("ta_first_name"));
                        trafficAgent.lastName = reader.IsDBNull(reader.GetOrdinal("ta_last_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("ta_last_name"));
                        projectFeatureFromDb.properties.trafficAgent = trafficAgent;

                        User costLastModifiedBy = new User();
                        costLastModifiedBy.uuid = reader.IsDBNull(reader.GetOrdinal("costs_last_modified_by"))
                            ? ""
                            : reader.GetGuid(reader.GetOrdinal("costs_last_modified_by")).ToString();
                        costLastModifiedBy.firstName = reader.IsDBNull(reader.GetOrdinal("cm_first_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("cm_first_name"));
                        costLastModifiedBy.lastName = reader.IsDBNull(reader.GetOrdinal("cm_last_name"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("cm_last_name"));
                        projectFeatureFromDb.properties.costLastModifiedBy = costLastModifiedBy;

                        projectFeatureFromDb.properties.description = reader.IsDBNull(reader.GetOrdinal("description"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("description"));
                        projectFeatureFromDb.properties.created = reader.IsDBNull(reader.GetOrdinal("created"))
                            ? DateTime.MinValue
                            : reader.GetDateTime(reader.GetOrdinal("created"));
                        projectFeatureFromDb.properties.lastModified = reader.IsDBNull(reader.GetOrdinal("last_modified"))
                            ? DateTime.MinValue
                            : reader.GetDateTime(reader.GetOrdinal("last_modified"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_from")))
                            projectFeatureFromDb.properties.finishEarlyTo = reader.GetDateTime(reader.GetOrdinal("date_from"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_to")))
                            projectFeatureFromDb.properties.finishLateTo = reader.GetDateTime(reader.GetOrdinal("date_to"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_optimum")))
                            projectFeatureFromDb.properties.finishEarlyTo = reader.GetDateTime(reader.GetOrdinal("date_optimum"));
                        else
                            projectFeatureFromDb.properties.finishEarlyTo = null;
                        projectFeatureFromDb.properties.costs = reader.IsDBNull(reader.GetOrdinal("costs"))
                            ? 0m
                            : reader.GetDecimal(reader.GetOrdinal("costs"));

                        projectFeatureFromDb.properties.costsType = reader.IsDBNull(reader.GetOrdinal("costs_type"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("costs_type"));

                        if (User.IsInRole("administrator") || User.IsInRole("territorymanager"))
                        {
                            projectFeatureFromDb.properties.isEditingAllowed = true;
                        }

                        projectFeatureFromDb.properties.status = reader.IsDBNull(reader.GetOrdinal("status"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("status"));

                        projectFeatureFromDb.properties.isInInternet = reader.IsDBNull(reader.GetOrdinal("in_internet"))
                            ? false
                            : reader.GetBoolean(reader.GetOrdinal("in_internet"));
                        projectFeatureFromDb.properties.billingAddress1 = reader.IsDBNull(reader.GetOrdinal("billing_address1"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("billing_address1"));
                        projectFeatureFromDb.properties.billingAddress2 = reader.IsDBNull(reader.GetOrdinal("billing_address2"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("billing_address2"));
                        projectFeatureFromDb.properties.investmentNo = reader.IsDBNull(reader.GetOrdinal("investment_no"))
                            ? 0
                            : reader.GetInt32(reader.GetOrdinal("investment_no"));
                        projectFeatureFromDb.properties.pdbFid = reader.IsDBNull(reader.GetOrdinal("pdb_fid"))
                            ? 0
                            : reader.GetInt32(reader.GetOrdinal("pdb_fid"));
                        projectFeatureFromDb.properties.strabakoNo = reader.IsDBNull(reader.GetOrdinal("strabako_no"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("strabako_no"));

                        projectFeatureFromDb.properties.dateSks = reader.IsDBNull(reader.GetOrdinal("date_sks"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_sks"));
                        projectFeatureFromDb.properties.dateSksPlanned = reader.IsDBNull(reader.GetOrdinal("date_sks_planned"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_sks_planned"));
                        projectFeatureFromDb.properties.sksNo = reader.IsDBNull(reader.GetOrdinal("sks_no"))
                            ? (long?)null
                            : reader.GetInt64(reader.GetOrdinal("sks_no"));                         
                        projectFeatureFromDb.properties.sksHistory = System.Text.Json.JsonSerializer.Deserialize<SksHistoryEntry[]>(
                            reader.GetString(reader.GetOrdinal("sks_history"))) ?? Array.Empty<SksHistoryEntry>();
                        projectFeatureFromDb.properties.dateKap = reader.IsDBNull(reader.GetOrdinal("date_kap"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_kap"));
                        projectFeatureFromDb.properties.dateOks = reader.IsDBNull(reader.GetOrdinal("date_oks"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_oks"));
                        projectFeatureFromDb.properties.dateGlTba = reader.IsDBNull(reader.GetOrdinal("date_gl_tba"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_gl_tba"));

                        projectFeatureFromDb.properties.comment = reader.IsDBNull(reader.GetOrdinal("comment"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("comment"));
                        projectFeatureFromDb.properties.sessionComment1 = reader.IsDBNull(reader.GetOrdinal("session_comment_1"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("session_comment_1"));
                        projectFeatureFromDb.properties.sessionComment2 = reader.IsDBNull(reader.GetOrdinal("session_comment_2"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("session_comment_2"));
                        projectFeatureFromDb.properties.sessionComment3 = reader.IsDBNull(reader.GetOrdinal("session_comment_3"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("session_comment_3"));
                        projectFeatureFromDb.properties.section = reader.IsDBNull(reader.GetOrdinal("section"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("section"));
                        projectFeatureFromDb.properties.type = reader.IsDBNull(reader.GetOrdinal("type"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("type"));
                        projectFeatureFromDb.properties.projectType = reader.IsDBNull(reader.GetOrdinal("projecttype"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("projecttype"));
                        projectFeatureFromDb.properties.projectKind = reader.IsDBNull(reader.GetOrdinal("projectkind"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("projectkind"));
                        projectFeatureFromDb.properties.workingTitle = reader.IsDBNull(reader.GetOrdinal("working_title"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("working_title"));
                        projectFeatureFromDb.properties.implementationByThird = reader.IsDBNull(reader.GetOrdinal("implementation_by_third"))
                            ? false
                            : reader.GetBoolean(reader.GetOrdinal("implementation_by_third"));
                        projectFeatureFromDb.properties.overarchingMeasure = reader.IsDBNull(reader.GetOrdinal("overarching_measure"))
                            ? false
                            : reader.GetBoolean(reader.GetOrdinal("overarching_measure"));
                        projectFeatureFromDb.properties.desiredYearFrom = reader.IsDBNull(reader.GetOrdinal("desired_year_from"))
                            ? -1
                            : reader.GetInt32(reader.GetOrdinal("desired_year_from"));
                        projectFeatureFromDb.properties.desiredYearTo = reader.IsDBNull(reader.GetOrdinal("desired_year_to"))
                            ? -1
                            : reader.GetInt32(reader.GetOrdinal("desired_year_to"));
                        if (!reader.IsDBNull(reader.GetOrdinal("start_of_construction")))
                            projectFeatureFromDb.properties.startOfConstruction =
                                reader.GetDateTime(reader.GetOrdinal("start_of_construction"));
                        if (!reader.IsDBNull(reader.GetOrdinal("end_of_construction")))
                            projectFeatureFromDb.properties.endOfConstruction =
                                reader.GetDateTime(reader.GetOrdinal("end_of_construction"));
                        projectFeatureFromDb.properties.consultDue = reader.IsDBNull(reader.GetOrdinal("consult_due"))
                            ? DateTime.MinValue
                            : reader.GetDateTime(reader.GetOrdinal("consult_due"));
                        projectFeatureFromDb.properties.projectNo = reader.IsDBNull(reader.GetOrdinal("project_no"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("project_no"));
                        projectFeatureFromDb.properties.roadWorkActivityNo = reader.IsDBNull(reader.GetOrdinal("roadworkactivity_no"))
                            ? ""
                            : reader.GetString(reader.GetOrdinal("roadworkactivity_no"));                                                        
                        projectFeatureFromDb.properties.isPrivate = reader.IsDBNull(reader.GetOrdinal("private"))
                            ? false
                            : reader.GetBoolean(reader.GetOrdinal("private"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_accept")))
                            projectFeatureFromDb.properties.dateAccept = reader.GetDateTime(reader.GetOrdinal("date_accept"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_guarantee")))
                            projectFeatureFromDb.properties.dateGuarantee = reader.GetDateTime(reader.GetOrdinal("date_guarantee"));
                        if (!reader.IsDBNull(reader.GetOrdinal("is_study")))
                            projectFeatureFromDb.properties.isStudy = reader.GetBoolean(reader.GetOrdinal("is_study"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_study_start")))
                            projectFeatureFromDb.properties.dateStudyStart =
                                reader.GetDateTime(reader.GetOrdinal("date_study_start"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_study_end")))
                            projectFeatureFromDb.properties.dateStudyEnd = reader.GetDateTime(reader.GetOrdinal("date_study_end"));
                        // removed in #650
                        //if (!reader.IsDBNull(reader.GetOrdinal("is_desire")))
                        //    projectFeatureFromDb.properties.isDesire = reader.GetBoolean(reader.GetOrdinal("is_desire"));
                        //if (!reader.IsDBNull(reader.GetOrdinal("date_desire_start")))
                        //    projectFeatureFromDb.properties.dateDesireStart =
                        //        reader.GetDateTime(reader.GetOrdinal("date_desire_start"));
                        //if (!reader.IsDBNull(reader.GetOrdinal("date_desire_end")))
                        //    projectFeatureFromDb.properties.dateDesireEnd =
                        //        reader.GetDateTime(reader.GetOrdinal("date_desire_end"));
                        if (!reader.IsDBNull(reader.GetOrdinal("is_particip")))
                            projectFeatureFromDb.properties.isParticip = reader.GetBoolean(reader.GetOrdinal("is_particip"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_particip_start")))
                            projectFeatureFromDb.properties.dateParticipStart =
                                reader.GetDateTime(reader.GetOrdinal("date_particip_start"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_particip_end")))
                            projectFeatureFromDb.properties.dateParticipEnd =
                                reader.GetDateTime(reader.GetOrdinal("date_particip_end"));
                        if (!reader.IsDBNull(reader.GetOrdinal("is_plan_circ")))
                            projectFeatureFromDb.properties.isPlanCirc = reader.GetBoolean(reader.GetOrdinal("is_plan_circ"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_plan_circ_start")))
                            projectFeatureFromDb.properties.datePlanCircStart =
                                reader.GetDateTime(reader.GetOrdinal("date_plan_circ_start"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_plan_circ_end")))
                            projectFeatureFromDb.properties.datePlanCircEnd =
                                reader.GetDateTime(reader.GetOrdinal("date_plan_circ_end"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_consult_start1")))
                            projectFeatureFromDb.properties.dateConsultStart1 =
                                reader.GetDateTime(reader.GetOrdinal("date_consult_start1"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_consult_end1")))
                            projectFeatureFromDb.properties.dateConsultEnd1 =
                                reader.GetDateTime(reader.GetOrdinal("date_consult_end1"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_consult_start2")))
                            projectFeatureFromDb.properties.dateConsultStart2 =
                                reader.GetDateTime(reader.GetOrdinal("date_consult_start2"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_consult_end2")))
                            projectFeatureFromDb.properties.dateConsultEnd2 =
                                reader.GetDateTime(reader.GetOrdinal("date_consult_end2"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_consult_close")))
                            projectFeatureFromDb.properties.dateConsultClose =
                                reader.GetDateTime(reader.GetOrdinal("date_consult_close"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_report_start")))
                            projectFeatureFromDb.properties.dateReportStart =
                                reader.GetDateTime(reader.GetOrdinal("date_report_start"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_report_end")))
                            projectFeatureFromDb.properties.dateReportEnd =
                                reader.GetDateTime(reader.GetOrdinal("date_report_end"));
                        if (!reader.IsDBNull(reader.GetOrdinal("date_report_close")))
                            projectFeatureFromDb.properties.dateReportClose =
                                reader.GetDateTime(reader.GetOrdinal("date_report_close"));
                        // removed in #650
                        //if (!reader.IsDBNull(reader.GetOrdinal("date_info_start")))
                        //    projectFeatureFromDb.properties.dateInfoStart =
                        //        reader.GetDateTime(reader.GetOrdinal("date_info_start"));
                        //if (!reader.IsDBNull(reader.GetOrdinal("date_info_end")))
                        //    projectFeatureFromDb.properties.dateInfoEnd =
                        //        reader.GetDateTime(reader.GetOrdinal("date_info_end"));
                        //if (!reader.IsDBNull(reader.GetOrdinal("date_info_close")))
                        //    projectFeatureFromDb.properties.dateInfoClose =
                        //        reader.GetDateTime(reader.GetOrdinal("date_info_close"));
                        if (!reader.IsDBNull(reader.GetOrdinal("is_aggloprog")))
                            projectFeatureFromDb.properties.isAggloprog = reader.GetBoolean(reader.GetOrdinal("is_aggloprog"));
                        if (!reader.IsDBNull(reader.GetOrdinal("is_traffic_regulation_required")))
                            projectFeatureFromDb.properties.isTrafficRegulationRequired = reader.GetBoolean(reader.GetOrdinal("is_traffic_regulation_required"));
                        // removed in #650
                        //if (!reader.IsDBNull(reader.GetOrdinal("date_of_acceptance")))
                        //    projectFeatureFromDb.properties.dateOfAcceptance =
                        //        reader.GetDateTime(reader.GetOrdinal("date_of_acceptance"));
                        if (!reader.IsDBNull(reader.GetOrdinal("url")))
                            projectFeatureFromDb.properties.url = reader.GetString(reader.GetOrdinal("url"));

                        // Both approval dates are optional in the imported portfolio.
                        projectFeatureFromDb.properties.projectStudyApproved =
                            reader.GetNullableDateTime("project_study_approved");
                        projectFeatureFromDb.properties.datePrestudyWorkEnd =
                            reader.GetNullableDateTime("date_prestudy_work_end");
                        projectFeatureFromDb.properties.studyApproved =
                            reader.GetNullableDateTime("study_approved");

                        projectFeatureFromDb.properties.dateSksReal = reader.IsDBNull(reader.GetOrdinal("date_sks_real"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_sks_real"));
                        projectFeatureFromDb.properties.dateKapReal = reader.IsDBNull(reader.GetOrdinal("date_kap_real"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_kap_real"));
                        projectFeatureFromDb.properties.dateOksReal = reader.IsDBNull(reader.GetOrdinal("date_oks_real"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_oks_real"));
                        projectFeatureFromDb.properties.dateGlTbaReal = reader.IsDBNull(reader.GetOrdinal("date_gl_tba_real"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_gl_tba_real"));
                        projectFeatureFromDb.properties.dateStartInconsult1 = reader.IsDBNull(reader.GetOrdinal("date_start_inconsult1"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_start_inconsult1"));
                        projectFeatureFromDb.properties.dateStartVerified1 = reader.IsDBNull(reader.GetOrdinal("date_start_verified1"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_start_verified1"));
                        projectFeatureFromDb.properties.dateStartInconsult2 = reader.IsDBNull(reader.GetOrdinal("date_start_inconsult2"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_start_inconsult2"));                            
                        projectFeatureFromDb.properties.dateStartVerified2 = reader.IsDBNull(reader.GetOrdinal("date_start_verified2"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_start_verified2"));
                        projectFeatureFromDb.properties.dateStartReporting = reader.IsDBNull(reader.GetOrdinal("date_start_reporting"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_start_reporting"));
                        projectFeatureFromDb.properties.dateStartSuspended = reader.IsDBNull(reader.GetOrdinal("date_start_suspended"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("date_start_suspended"));
                        projectFeatureFromDb.properties.statusBeforeSuspended =
                            reader.IsDBNull(reader.GetOrdinal("status_before_suspended"))
                                ? null
                                : reader.GetString(reader.GetOrdinal("status_before_suspended"));
                        projectFeatureFromDb.properties.commentStartSuspended =
                            reader.IsDBNull(reader.GetOrdinal("comment_start_suspended"))
                                ? null
                                : reader.GetString(reader.GetOrdinal("comment_start_suspended"));
                        projectFeatureFromDb.properties.dateStartCoordinated =
                            reader.IsDBNull(reader.GetOrdinal("date_start_coordinated"))
                                ? null
                                : reader.GetDateTime(reader.GetOrdinal("date_start_coordinated"));
                        projectFeatureFromDb.properties.isOksActive = reader.IsDBNull(reader.GetOrdinal("oks_active"))
                            ? false
                            : reader.GetBoolean(reader.GetOrdinal("oks_active"));
                        projectFeatureFromDb.properties.costLastModified = reader.IsDBNull(reader.GetOrdinal("costs_last_modified"))
                            ? null
                            : reader.GetDateTime(reader.GetOrdinal("costs_last_modified"));

                        Polygon ntsPoly = reader.IsDBNull(reader.GetOrdinal("geom"))
                            ? Polygon.Empty
                            : reader.GetValue(reader.GetOrdinal("geom")) as Polygon;
                        projectFeatureFromDb.geometry = new RoadworkPolygon(ntsPoly);

                        projectsFromDb.Add(projectFeatureFromDb);
                    }
                }

                foreach (RoadWorkActivityFeature projectFeatureFromDb in projectsFromDb)
                {

                    NpgsqlCommand selectDocAttsComm = pgConn.CreateCommand();
                    selectDocAttsComm.CommandText = "SELECT uuid, filename FROM \"wtb_ssp_documents\" " +
                        "WHERE roadworkactivity=@roadworkactivity";
                    selectDocAttsComm.Parameters.AddWithValue("roadworkactivity", new Guid(projectFeatureFromDb.properties.uuid));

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
                    projectFeatureFromDb.properties.documentAtts = multipleDocumentsAttributes.ToArray();
                }


                foreach (RoadWorkActivityFeature activityFromDb in projectsFromDb)
                {
                    NpgsqlCommand selectRoadWorkNeedsComm = pgConn.CreateCommand();
                    selectRoadWorkNeedsComm.CommandText = @"SELECT uuid_roadwork_need
                            FROM ""wtb_ssp_activities_to_needs""
                            WHERE uuid_roadwork_activity = @uuid_roadwork_activity";
                    selectRoadWorkNeedsComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(activityFromDb.properties.uuid));

                    using (NpgsqlDataReader roadWorkNeedReader = await selectRoadWorkNeedsComm.ExecuteReaderAsync())
                    {
                        List<string> roadWorkNeedsUuids = new List<string>();
                        while (roadWorkNeedReader.Read())
                        {
                            if (!roadWorkNeedReader.IsDBNull(0))
                                roadWorkNeedsUuids.Add(roadWorkNeedReader.GetGuid(0).ToString());
                        }
                        activityFromDb.properties.roadWorkNeedsUuids = roadWorkNeedsUuids.ToArray();
                    }

                    if (!summary)
                    {
                        NpgsqlCommand selectHistoryComm = pgConn.CreateCommand();
                        selectHistoryComm.CommandText = @"SELECT uuid, changedate, who, what, usercomment
                            FROM ""wtb_ssp_activities_history"" WHERE uuid_roadwork_activity = :uuid_roadwork_activity
                            ORDER BY changedate DESC";
                        selectHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(activityFromDb.properties.uuid));

                        using (NpgsqlDataReader activityHistoryReader = await selectHistoryComm.ExecuteReaderAsync())
                        {
                            List<ActivityHistoryItem> activityHistoryItems = new List<ActivityHistoryItem>();
                            while (activityHistoryReader.Read())
                            {
                                ActivityHistoryItem activityHistoryItem = new ActivityHistoryItem();
                                activityHistoryItem.uuid = activityHistoryReader.IsDBNull(0) ? "" : activityHistoryReader.GetGuid(0).ToString();
                                activityHistoryItem.changeDate = activityHistoryReader.IsDBNull(1) ? DateTime.MinValue : activityHistoryReader.GetDateTime(1);
                                activityHistoryItem.who = activityHistoryReader.IsDBNull(2) ? "" : activityHistoryReader.GetString(2);
                                activityHistoryItem.what = activityHistoryReader.IsDBNull(3) ? "" : activityHistoryReader.GetString(3);
                                activityHistoryItem.userComment = activityHistoryReader.IsDBNull(4) ? "" : activityHistoryReader.GetString(4);

                                activityHistoryItems.Add(activityHistoryItem);
                            }
                            activityFromDb.properties.activityHistory = activityHistoryItems.ToArray();
                        }
                    }

                    NpgsqlCommand selectInvolvedUsersComm = pgConn.CreateCommand();
                    selectInvolvedUsersComm.CommandText = @"SELECT users.uuid, users.last_name,
                                        users.first_name, users.e_mail, org.uuid,
                                        org.name, org.abbreviation
                                    FROM ""wtb_ssp_act_partic"" partic
                                    LEFT JOIN ""wtb_ssp_users"" users
                                    ON partic.participant = users.uuid
                                    LEFT JOIN ""wtb_ssp_organisationalunits"" org
                                    ON users.org_unit = org.uuid
                                    WHERE partic.road_act=@uuid";
                    selectInvolvedUsersComm.Parameters.AddWithValue("uuid", new Guid(activityFromDb.properties.uuid));

                    using (NpgsqlDataReader involvedUsersReader = await selectInvolvedUsersComm.ExecuteReaderAsync())
                    {
                        List<User> involvedUsers = new List<User>();
                        while (involvedUsersReader.Read())
                        {
                            if (!involvedUsersReader.IsDBNull(0))
                            {
                                User involvedUser = new User();
                                involvedUser.uuid = involvedUsersReader.GetGuid(0).ToString();
                                involvedUser.lastName = involvedUsersReader.GetString(1);
                                involvedUser.firstName = involvedUsersReader.GetString(2);
                                involvedUser.mailAddress = involvedUsersReader.GetString(3);
                                involvedUser.organisationalUnit.uuid = involvedUsersReader.GetGuid(4).ToString();
                                involvedUser.organisationalUnit.name = involvedUsersReader.GetString(5);
                                involvedUser.organisationalUnit.abbreviation = involvedUsersReader.GetString(6);

                                involvedUsers.Add(involvedUser);
                            }
                        }
                        activityFromDb.properties.involvedUsers = involvedUsers.ToArray();
                    }
                }

                pgConn.Close();
            }

            return projectsFromDb.ToArray();
        }

        // GET roadworkactivity/projecttypes/
        [HttpGet]
        [Route("/Roadworkactivity/Projecttypes/")]
        [Authorize]
        public IEnumerable<EnumType> GetProjectTypes()
        {
            List<EnumType> result = new List<EnumType>();
            // get data of current user from database:
            using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
            {
                pgConn.Open();
                NpgsqlCommand selectComm = pgConn.CreateCommand();
                selectComm.CommandText = "SELECT code, name, is_minor_work FROM \"wtb_ssp_projecttypes\"";

                using (NpgsqlDataReader reader = selectComm.ExecuteReader())
                {
                    EnumType projectType;
                    while (reader.Read())
                    {
                        projectType = new EnumType();
                        projectType.code = reader.IsDBNull(0) ? "" : reader.GetString(0);
                        projectType.name = reader.IsDBNull(1) ? "" : reader.GetString(1);
                        projectType.isMinorWork = reader.GetBoolean(2);
                        result.Add(projectType);
                    }
                }
                pgConn.Close();
            }
            return result.ToArray();
        }

        // POST roadworkactivity/
        [HttpPost]
        [Authorize(Roles = "territorymanager,administrator")]
        public ActionResult<RoadWorkActivityFeature> AddActivity([FromBody] RoadWorkActivityFeature roadWorkActivityFeature)
        {
            try
            {
                Polygon roadWorkActivityPoly = roadWorkActivityFeature.geometry.getNtsPolygon();
                Coordinate[] coordinates = roadWorkActivityPoly.Coordinates;

                if (!(bool)roadWorkActivityFeature.properties.isPrivate)
                {
                    _logger.LogError("User tried to add instead of update a public roadwork activity, " +
                        "which is not allowed");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-3";
                    return Ok(roadWorkActivityFeature);
                }

                if (coordinates.Length < 3)
                {
                    _logger.LogWarning("Roadwork activity polygon has less than 3 coordinates");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-7";
                    return Ok(roadWorkActivityFeature);
                }

                ConfigurationData configData = AppConfigController.getConfigurationFromDb(false);

                // only if project area is greater than min area size:
                if (roadWorkActivityPoly.Area <= configData.minAreaSize)
                {
                    _logger.LogWarning("Roadwork need area is less than or equal " + configData.minAreaSize + "qm");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-8";
                    return Ok(roadWorkActivityFeature);
                }

                // only if project area is smaller than max area size:
                if (roadWorkActivityPoly.Area > configData.maxAreaSize)
                {
                    _logger.LogWarning("Roadwork need area is greater than " + configData.maxAreaSize + "qm");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-16";
                    return Ok(roadWorkActivityFeature);
                }

                if (roadWorkActivityFeature.properties.finishEarlyTo! > roadWorkActivityFeature.properties.finishLateTo)
                {
                    _logger.LogWarning("The finish from date of a roadwork activity cannot be higher than its finish to date");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-19";
                    return Ok(roadWorkActivityFeature);
                }

                if (roadWorkActivityFeature.properties.isAggloprog != null &&
                        (bool)roadWorkActivityFeature.properties.isAggloprog)
                    roadWorkActivityFeature.properties.isOksActive = true;

                if (roadWorkActivityFeature.properties.projectNo == null)
                    roadWorkActivityFeature.properties.projectNo = "";
                else roadWorkActivityFeature.properties.projectNo = roadWorkActivityFeature.properties.projectNo.Trim();

                User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);

                ConfigurationData configurationData = AppConfigController.getConfigurationFromDb(false);

                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {

                    pgConn.Open();                    

                    if (roadWorkActivityFeature.properties.name == null || roadWorkActivityFeature.properties.name == "")
                    {
                        roadWorkActivityFeature.properties.name = HelperFunctions.getAddressNames(roadWorkActivityPoly, pgConn);
                    }

                    roadWorkActivityFeature.properties.uuid = Guid.NewGuid().ToString();

                    using NpgsqlTransaction trans = pgConn.BeginTransaction();

                    NpgsqlCommand insertComm = pgConn.CreateCommand();
                    insertComm.CommandText = @"INSERT INTO ""wtb_ssp_roadworkactivities""
                                    (uuid, name, projectmanager, traffic_agent, description, is_minor_work,
                                    project_no, roadworkactivity_no, comment, session_comment_1, session_comment_2, session_comment_3, section, type, projecttype, projectkind, working_title,
                                    implementation_by_third, overarching_measure, desired_year_from, desired_year_to, 
                                    start_of_construction, end_of_construction, consult_due,
                                    created, last_modified, date_from, date_optimum, date_to,
                                    costs, costs_type, status, in_internet, billing_address1,
                                    billing_address2, investment_no, date_sks,
                                    date_kap, private, date_consult_start1, date_consult_end1,
                                    date_consult_start2, date_consult_end2, date_report_start, date_report_end,
                                    url, oks_active, oks_active_last_modified,strabako_no, date_sks_planned, sks_no, geom,
                                    planned_tasks, constraints_dependencies, acquisition_planned,
                                    -- Aggloprogramm
                                    part_of_aggloprogram, aggloprogram_link, aggloprogram_generation_text, aggloprogram_measure_number, aggloprogram_are_code, aggloprogram_are_description, 
                                    aggloprogram_due_date, aggloprogram_cost_total, aggloprogram_cost_canton, aggloprogram_comment,
                                    -- Vorstudie
                                    prestudy, prestudy_sks, prestudy_duration, prestudy_contractor,
                                    prestudy_detail, prestudy_vk_er_confirmed, date_prestudy_vk_er_confirmed, prestudy_vk_er_number,
                                    -- Betroffene Themen
                                    bus_stops_shelters_affected, structures_affected, roadDrainage_affected, houseConnections_affected, 
                                    wasteFacilities_affected, technical_installations_affected, trees_affected, street_furniture_affected, 
                                    urban_climate_affected, subject_to_depaving, pedestrians_cycling_affected, disability_equality_affected,
                                    -- Private betroffen
                                    private_entity_affected, private_entity_extent, private_entity_requirements, private_entity_acquisition, 
                                    private_entity_is_initiator,
                                    -- Provis (Abacus)
                                    erp_number,
                                    -- Ressourcen
                                    date_staff_resources_apr_confirmed, staff_resources_apr_confirmed, 
                                    cost_estimate_apr_confirmed, date_cost_estimate_apr_confirmed,
                                    -- Projektierungsauftrag
                                    core_drilling_contracted, date_core_drilling_contracted,
                                    quotes_requested, date_quotes_requested,
                                    quotes_reviewed, date_quotes_reviewed, 
                                    afm_checked, date_afm_checked,
                                    -- Ausgabengenehmigung und Ablage
                                    pre_reviewed_by_cf, date_pre_reviewed_by_cf, pre_reviewed_by_rd, date_pre_reviewed_by_rd, formally_approved,
                                    date_formally_approved, filed_in_fabasoft, date_filed_in_fabasoft, gis_updated, date_gis_updated,
                                    -- Dates
						            date_design_assignment_issued, date_apr_design_completion, date_apr_construction_completion,
                                    date_prepare_edc_start,
                                    date_prepare_edc_end, date_handover_to_apk, date_handover_to_apr,
                                    date_request_design_budget, date_project_approval_start, date_project_approval_end, 
                                    date_construction_budget_approval_start, date_construction_budget_approval_end, date_submission_start,
                                    date_submission_end, date_start_of_construction_real, date_end_of_construction_real,
                                    date_final_pavement_start, date_final_pavement_end, date_project_budget_finalized,
                                    road_condition, road_condition_date, road_condition_comment)
                                    VALUES (@uuid, @name, @projectmanager, @traffic_agent,
                                    @description, @is_minor_work, @project_no, 
                                    @roadworkactivity_no,
                                    @comment, @session_comment_1, @session_comment_2, @session_comment_3, @section, @type, @projecttype, @projectkind, @working_title,
                                    @implementation_by_third, @overarching_measure, @desired_year_from, @desired_year_to, 
                                    @start_of_construction, @end_of_construction, @consult_due,
                                    current_timestamp, current_timestamp, @date_from, @date_optimum,
                                    @date_to, @costs, @costs_type, @status, @in_internet, @billing_address1,
                                    @billing_address2, @investment_no, @date_sks, @date_kap,
                                    @private, @date_consult_start1, @date_consult_end1, @date_consult_start2, @date_consult_end2,
                                    @date_report_start, @date_report_end, @url, @oks_active, @oks_active_last_modified,
                                    @strabako_no, @date_sks_planned, @sks_no, @geom,
                                    @planned_tasks, @constraints_dependencies, @acquisition_planned,
                                    -- Aggloprogramm
                                    @part_of_aggloprogram, @aggloprogram_link, @aggloprogram_generation, @aggloprogram_measure_number, @aggloprogram_are_code, @aggloprogram_are_description, 
                                    @aggloprogram_due_date, @aggloprogram_cost_total, @aggloprogram_cost_canton, @aggloprogram_comment,
                                    -- Vorstudie
                                    @prestudy, @prestudy_sks, @prestudy_duration, @prestudy_contractor,
                                    @prestudy_detail, @prestudy_vk_er_confirmed, @date_prestudy_vk_er_confirmed, @prestudy_vk_er_number,
                                    -- Betroffene Themen
                                    @bus_stops_shelters_affected, @structures_affected, @roadDrainage_affected, @houseConnections_affected, 
                                    @wasteFacilities_affected, @technical_installations_affected, @trees_affected, @street_furniture_affected, 
                                    @urban_climate_affected, @subject_to_depaving, @pedestrians_cycling_affected, @disability_equality_affected,
                                    -- Private betroffen
                                    @private_entity_affected, @private_entity_extent, @private_entity_requirements, @private_entity_acquisition, 
                                    @private_entity_is_initiator,
                                    -- Provis (Abacus)
                                    @erp_number,
                                    -- Ressourcen
                                    @date_staff_resources_apr_confirmed, @staff_resources_apr_confirmed,
                                    @cost_estimate_apr_confirmed, @date_cost_estimate_apr_confirmed,
                                    -- Projektierungsauftrag
                                    @core_drilling_contracted, @date_core_drilling_contracted,
                                    @quotes_requested, @date_quotes_requested,
                                    @quotes_reviewed, @date_quotes_reviewed, 
                                    @afm_checked, @date_afm_checked,
                                    -- Ausgabengenehmigung und Ablage
                                    @pre_reviewed_by_cf, @date_pre_reviewed_by_cf, @pre_reviewed_by_rd, @date_pre_reviewed_by_rd, @formally_approved,
                                    @date_formally_approved, @filed_in_fabasoft, @date_filed_in_fabasoft, @gis_updated, @date_gis_updated,
                                    -- Dates
						            @date_design_assignment_issued, @date_apr_design_completion, @date_apr_construction_completion,
                                    @date_prepare_edc_start,
                                    @date_prepare_edc_end, @date_handover_to_apk, @date_handover_to_apr,
                                    @date_request_design_budget, @date_project_approval_start, @date_project_approval_end, 
                                    @date_construction_budget_approval_start, @date_construction_budget_approval_end, @date_submission_start,
                                    @date_submission_end, @date_start_of_construction_real, @date_end_of_construction_real,
                                    @date_final_pavement_start, @date_final_pavement_end, @date_project_budget_finalized,
                                    @road_condition, @road_condition_date, @road_condition_comment)";
                    RoadWorkActivityMapper.AddParameters(insertComm.Parameters, roadWorkActivityFeature.properties);
                    insertComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));
                    if (roadWorkActivityFeature.properties.projectManager.uuid != "")
                    {
                        insertComm.Parameters.AddWithValue("projectmanager", new Guid(roadWorkActivityFeature.properties.projectManager.uuid));
                    }
                    else
                    {
                        insertComm.Parameters.AddWithValue("projectmanager", DBNull.Value);
                    }
                    if (roadWorkActivityFeature.properties.trafficAgent.uuid != "")
                    {
                        insertComm.Parameters.AddWithValue("traffic_agent", new Guid(roadWorkActivityFeature.properties.trafficAgent.uuid));
                    }
                    else
                    {
                        insertComm.Parameters.AddWithValue("traffic_agent", DBNull.Value);
                    }
                    insertComm.Parameters.AddWithValue("name", roadWorkActivityFeature.properties.name);
                    insertComm.Parameters.AddWithValue("description", roadWorkActivityFeature.properties.description);
                    insertComm.Parameters.AddWithValue("date_from", roadWorkActivityFeature.properties.finishEarlyTo != null ? roadWorkActivityFeature.properties.finishEarlyTo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("date_optimum", roadWorkActivityFeature.properties.finishOptimumTo != null ? roadWorkActivityFeature.properties.finishOptimumTo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("date_to", roadWorkActivityFeature.properties.finishLateTo != null ? roadWorkActivityFeature.properties.finishLateTo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("costs", roadWorkActivityFeature.properties.costs <= 0 ? DBNull.Value : roadWorkActivityFeature.properties.costs);
                    insertComm.Parameters.AddWithValue("costs_type", roadWorkActivityFeature.properties.costsType);
                    insertComm.Parameters.AddWithValue("status", "review");
                    insertComm.Parameters.AddWithValue("in_internet", roadWorkActivityFeature.properties.isInInternet);
                    insertComm.Parameters.AddWithValue("billing_address1", roadWorkActivityFeature.properties.billingAddress1);
                    insertComm.Parameters.AddWithValue("billing_address2", roadWorkActivityFeature.properties.billingAddress2);
                    insertComm.Parameters.AddWithValue("investment_no", roadWorkActivityFeature.properties.investmentNo == 0 ? DBNull.Value : roadWorkActivityFeature.properties.investmentNo);
                    insertComm.Parameters.AddWithValue("comment", roadWorkActivityFeature.properties.comment);
                    insertComm.Parameters.AddWithValue("session_comment_1", roadWorkActivityFeature.properties.sessionComment1);
                    insertComm.Parameters.AddWithValue("session_comment_2", roadWorkActivityFeature.properties.sessionComment2);
                    insertComm.Parameters.AddWithValue("session_comment_3", roadWorkActivityFeature.properties.sessionComment3);
                    insertComm.Parameters.AddWithValue("section", roadWorkActivityFeature.properties.section);
                    insertComm.Parameters.AddWithValue("type", roadWorkActivityFeature.properties.type);
                    insertComm.Parameters.AddWithValue("projecttype", roadWorkActivityFeature.properties.projectType == "" ? DBNull.Value : roadWorkActivityFeature.properties.projectType);
                    insertComm.Parameters.AddWithValue("projectkind", roadWorkActivityFeature.properties.projectKind == "" ? DBNull.Value : roadWorkActivityFeature.properties.projectKind);           
                    insertComm.Parameters.AddWithValue("working_title", roadWorkActivityFeature.properties.workingTitle ?? (object)DBNull.Value);
                    insertComm.Parameters.AddWithValue("implementation_by_third", roadWorkActivityFeature.properties.implementationByThird);
                    insertComm.Parameters.AddWithValue("overarching_measure", roadWorkActivityFeature.properties.overarchingMeasure);
                    insertComm.Parameters.AddWithValue("desired_year_from", roadWorkActivityFeature.properties.desiredYearFrom);
                    insertComm.Parameters.AddWithValue("desired_year_to", roadWorkActivityFeature.properties.desiredYearTo);
                    insertComm.Parameters.AddWithValue("start_of_construction", roadWorkActivityFeature.properties.startOfConstruction != null ? roadWorkActivityFeature.properties.startOfConstruction : DBNull.Value);
                    insertComm.Parameters.AddWithValue("end_of_construction", roadWorkActivityFeature.properties.endOfConstruction != null ? roadWorkActivityFeature.properties.endOfConstruction : DBNull.Value);
                    // removed in #650
                    //insertComm.Parameters.AddWithValue("date_of_acceptance", roadWorkActivityFeature.properties.dateOfAcceptance != null ? roadWorkActivityFeature.properties.dateOfAcceptance : DBNull.Value);
                    insertComm.Parameters.AddWithValue("project_no", roadWorkActivityFeature.properties.projectNo != null ? roadWorkActivityFeature.properties.projectNo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("roadworkactivity_no", roadWorkActivityFeature.properties.roadWorkActivityNo != null ? roadWorkActivityFeature.properties.roadWorkActivityNo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("private", roadWorkActivityFeature.properties.isPrivate);
                    insertComm.Parameters.AddWithValue("date_sks_planned", roadWorkActivityFeature.properties.dateSksPlanned != null ? roadWorkActivityFeature.properties.dateSksPlanned : DBNull.Value);
                    insertComm.Parameters.AddWithValue("sks_no", roadWorkActivityFeature.properties.sksNo != null ? roadWorkActivityFeature.properties.sksNo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("date_consult_start1", DateTime.Now.AddDays(7));
                    insertComm.Parameters.AddWithValue("date_consult_end1", DateTime.Now.AddDays(28));
                    insertComm.Parameters.AddWithValue("date_consult_start2", DateTime.Now.AddDays(35));
                    insertComm.Parameters.AddWithValue("date_consult_end2", DateTime.Now.AddDays(56));
                    insertComm.Parameters.AddWithValue("date_report_start", DateTime.Now.AddDays(63));
                    insertComm.Parameters.AddWithValue("date_report_end", DateTime.Now.AddDays(73));
                    insertComm.Parameters.AddWithValue("url", roadWorkActivityFeature.properties.url != null ? roadWorkActivityFeature.properties.url : DBNull.Value);
                    insertComm.Parameters.AddWithValue("oks_active", roadWorkActivityFeature.properties.isOksActive != null ? roadWorkActivityFeature.properties.isOksActive : DBNull.Value);
                    insertComm.Parameters.AddWithValue("strabako_no", roadWorkActivityFeature.properties.strabakoNo != null ? roadWorkActivityFeature.properties.strabakoNo : DBNull.Value);
                    insertComm.Parameters.AddWithValue("geom", roadWorkActivityPoly);

                    DateTime? nextKap = null;
                    DateTime nextKapTemp = DateTime.Now;
                    foreach (DateTime plannedDateKap in configurationData.plannedDatesKap)
                    {
                        if (plannedDateKap > nextKapTemp)
                        {
                            nextKap = plannedDateKap;
                            break;
                        }
                    }
                    insertComm.Parameters.AddWithValue("date_kap", nextKap == null ? DBNull.Value : nextKap);

                    DateTime? nextSks = null;
                    DateTime nextSksTemp = DateTime.Now.AddDays(66);
                    var plannedDatesSks = (roadWorkActivityFeature.properties.isMinorWork ?? false) ? configurationData.plannedDatesKms : configurationData.plannedDatesSks;
                    foreach (DateTime plannedDateSks in plannedDatesSks)
                    {
                        if (plannedDateSks > nextSksTemp)
                        {
                            nextSks = plannedDateSks;
                            break;
                        }
                    }
                    insertComm.Parameters.AddWithValue("consult_due", nextSks == null ? DBNull.Value : nextSks);
                    insertComm.Parameters.AddWithValue("date_sks", nextSks == null ? DBNull.Value : nextSks);

                    insertComm.ExecuteNonQuery();

                    // Insert additional parameters
                    RoadWorkApprovals roadWorkApprovals = roadWorkActivityFeature.properties.approvals;
                    roadWorkApprovals.uuidRoadworkActivity = roadWorkActivityFeature.properties.uuid;
                    using (NpgsqlCommand command = RoadWorkApprovalsMapper.CreateInsertOrUpdateCommand(pgConn, roadWorkApprovals))
                    {
                        command.ExecuteNonQuery();
                    }

                    NpgsqlCommand insertInvolvedUsersComm;
                    foreach (User involvedUser in roadWorkActivityFeature.properties.involvedUsers)
                    {
                        insertInvolvedUsersComm = pgConn.CreateCommand();
                        insertInvolvedUsersComm.CommandText = @"INSERT INTO ""wtb_ssp_act_partic""
                                    VALUES(@uuid, @road_act, @participant)";
                        insertInvolvedUsersComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertInvolvedUsersComm.Parameters.AddWithValue("road_act", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertInvolvedUsersComm.Parameters.AddWithValue("participant", new Guid(involvedUser.uuid));
                        insertInvolvedUsersComm.ExecuteNonQuery();
                    }

                    ActivityHistoryItem activityHistoryItem = new ActivityHistoryItem();
                    activityHistoryItem.uuid = Guid.NewGuid().ToString();
                    activityHistoryItem.changeDate = DateTime.Now;
                    activityHistoryItem.who = userFromDb.firstName + " " + userFromDb.lastName;
                    if (roadWorkActivityFeature.properties.isPrivate != null &&
                                (bool)roadWorkActivityFeature.properties.isPrivate)
                        activityHistoryItem.what = "Bauvorhaben als Entwurf erstellt";
                    else activityHistoryItem.what = "Bauvorhaben erstellt und publiziert";
                    activityHistoryItem.userComment = "";

                    roadWorkActivityFeature.properties.activityHistory = new ActivityHistoryItem[1];
                    roadWorkActivityFeature.properties.activityHistory[0] = activityHistoryItem;

                    NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                    insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                            (uuid, uuid_roadwork_activity, changedate, who, what)
                            VALUES
                            (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                    insertHistoryComm.Parameters.AddWithValue("uuid", new Guid(activityHistoryItem.uuid));
                    insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                    insertHistoryComm.Parameters.AddWithValue("changedate", activityHistoryItem.changeDate);
                    insertHistoryComm.Parameters.AddWithValue("who", activityHistoryItem.who);
                    insertHistoryComm.Parameters.AddWithValue("what", activityHistoryItem.what);

                    insertHistoryComm.ExecuteNonQuery();

                    if (roadWorkActivityFeature.properties.roadWorkNeedsUuids != null &&
                            roadWorkActivityFeature.properties.roadWorkNeedsUuids.Length != 0)
                    {
                        NpgsqlCommand insertRelationComm = pgConn.CreateCommand();
                        insertRelationComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_to_needs""
                                        (uuid, uuid_roadwork_need, uuid_roadwork_activity, activityrelationtype)
                                        VALUES(@uuid, @uuid_roadwork_need, @uuid_roadwork_activity, 'assignedneed')";
                        insertRelationComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertRelationComm.Parameters.AddWithValue("uuid_roadwork_need", new Guid(roadWorkActivityFeature.properties.roadWorkNeedsUuids[0]));
                        insertRelationComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertRelationComm.ExecuteNonQuery();

                        NpgsqlCommand updateNeedComm = pgConn.CreateCommand();
                        updateNeedComm.CommandText = @"UPDATE ""wtb_ssp_roadworkneeds""
                                    SET status='review'
                                    WHERE uuid=@uuid";
                        updateNeedComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.roadWorkNeedsUuids[0]));
                        updateNeedComm.ExecuteNonQuery();

                        insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Der Bedarf '" + roadWorkActivityFeature.properties.roadWorkNeedsUuids[0] +
                                            "' wurde neu verknüpft. Die neue Verknüpfung ist: Zugewiesener Bedarf";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);

                        insertHistoryComm.ExecuteNonQuery();
                    }

                    trans.Commit();
                }

            }
            catch (PostgresException ex) when (IsDuplicateRoadworkActivityNoViolation(ex))
            {
                _logger.LogWarning(ex, "Duplicate roadworkactivity_no while creating activity.");

                roadWorkActivityFeature = new RoadWorkActivityFeature();
                roadWorkActivityFeature.errorMessage = "Diese Bauvorhaben-Nr. ist bereits vergeben.";
                return Ok(roadWorkActivityFeature);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex.Message);
                roadWorkActivityFeature = new RoadWorkActivityFeature();
                roadWorkActivityFeature.errorMessage = "SSP-3";
                return Ok(roadWorkActivityFeature);
            }

            return Ok(roadWorkActivityFeature);
        }

        // PUT roadworkactivity/
        [HttpPut]
        [Authorize(Roles = "territorymanager,administrator")]
        public ActionResult<RoadWorkActivityFeature> UpdateActivity([FromBody] RoadWorkActivityFeature roadWorkActivityFeature)
        {
            try
            {
                if (roadWorkActivityFeature == null)
                {
                    _logger.LogWarning("No roadworkactivity received in update activity method.");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-3";
                    return Ok(roadWorkActivityFeature);
                }

                if (roadWorkActivityFeature.geometry == null ||
                        roadWorkActivityFeature.geometry.coordinates == null)
                {
                    _logger.LogWarning("Roadwork activity " + roadWorkActivityFeature.properties.uuid +
                            " has no geometry.");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-3";
                    return Ok(roadWorkActivityFeature);
                }


                if (roadWorkActivityFeature.geometry.coordinates.Length < 3)
                {
                    _logger.LogWarning("Roadwork activity " + roadWorkActivityFeature.properties.uuid +
                            " has less than three coordinates.");
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-3";
                    return Ok(roadWorkActivityFeature);
                }

                Polygon roadWorkActivityPoly = roadWorkActivityFeature.geometry.getNtsPolygon();

                if (!roadWorkActivityPoly.IsSimple)
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-10";
                    return Ok(roadWorkActivityFeature);
                }

                if (!roadWorkActivityPoly.IsValid)
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-11";
                    return Ok(roadWorkActivityFeature);
                }

                ConfigurationData configData = AppConfigController.getConfigurationFromDb(false);
                // only if project area is greater than min area size:
                if (roadWorkActivityPoly.Area <= configData.minAreaSize)
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-8";
                    return Ok(roadWorkActivityFeature);
                }

                // only if project area is smaller than max area size:
                if (roadWorkActivityPoly.Area > configData.maxAreaSize)
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-16";
                    return Ok(roadWorkActivityFeature);
                }

                if (roadWorkActivityFeature.properties.finishEarlyTo! > roadWorkActivityFeature.properties.finishLateTo)
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-19";
                    return Ok(roadWorkActivityFeature);
                }

                if ((bool)roadWorkActivityFeature.properties.isStudy &&
                        (roadWorkActivityFeature.properties.dateStudyStart == null ||
                        roadWorkActivityFeature.properties.dateStudyEnd == null))
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-35";
                    return Ok(roadWorkActivityFeature);
                }

                if (roadWorkActivityFeature.properties.dateStudyStart >
                        roadWorkActivityFeature.properties.dateStudyEnd)
                {
                    roadWorkActivityFeature = new RoadWorkActivityFeature();
                    roadWorkActivityFeature.errorMessage = "SSP-36";
                    return Ok(roadWorkActivityFeature);
                }

                if (roadWorkActivityFeature.properties.isAggloprog != null &&
                        (bool)roadWorkActivityFeature.properties.isAggloprog)
                    roadWorkActivityFeature.properties.isOksActive = true;

                User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);

                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {

                    pgConn.Open();

                    using NpgsqlTransaction trans = pgConn.BeginTransaction();

                    if (!User.IsInRole("administrator") && !User.IsInRole("territorymanager"))
                    {
                        NpgsqlCommand selectManagerOfActivityComm = pgConn.CreateCommand();
                        selectManagerOfActivityComm.CommandText = @"SELECT u.e_mail
                                    FROM ""wtb_ssp_roadworkactivities"" r
                                    LEFT JOIN ""wtb_ssp_users"" u ON r.projectmanager = u.uuid
                                    WHERE r.uuid=@uuid";
                        selectManagerOfActivityComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));

                        string eMailOfProjectManager = "";

                        using (NpgsqlDataReader reader = selectManagerOfActivityComm.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                eMailOfProjectManager = reader.IsDBNull(0) ? "" : reader.GetString(0);
                            }
                        }

                        string mailOfLoggedInUser = User.FindFirstValue(ClaimTypes.Email);

                        if (mailOfLoggedInUser != eMailOfProjectManager)
                        {
                            _logger.LogWarning("User " + mailOfLoggedInUser + " has no right to edit " +
                                "roadwork activity " + roadWorkActivityFeature.properties.uuid + " but tried " +
                                "to edit it.");
                            roadWorkActivityFeature.errorMessage = "SSP-31";
                            return Ok(roadWorkActivityFeature);
                        }

                    }

                    // Keep the existing assigned-need validation as a non-blocking warning.
                    // Imported activities can legitimately be edited without an assigned need.
                    // Removing or reassigning the last need remains protected in RoadWorkNeedController.
                    if (!(bool)roadWorkActivityFeature.properties.isPrivate)
                    {
                        int assignedNeedsCount = _countAssingedNeedsOfActivity(pgConn, roadWorkActivityFeature.properties.uuid);
                        if (assignedNeedsCount == 0)
                        {
                            _logger.LogWarning("Roadwork activity {ActivityUuid} has no assigned needs; saving the activity without blocking", roadWorkActivityFeature.properties.uuid);
                        }
                    }

                    NpgsqlCommand selectStatusComm = pgConn.CreateCommand();
                    selectStatusComm.CommandText = @"SELECT status, project_study_approved,
                                                        study_approved, private, status_before_suspended, sks_no, date_sks_planned, date_sks_real, roadworkactivity_no, is_minor_work, sks_history::text
                                                        FROM ""wtb_ssp_roadworkactivities""
                                                        WHERE uuid=@uuid
                                                        FOR UPDATE";
                    selectStatusComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));

                    string statusOfActivityInDb = "";
                    DateTime? projectStudyApprovedInDb = null;
                    DateTime? studyApprovedInDb = null;
                    bool isPrivateInDb = false;
                    string? statusBeforeSuspendedInDb = null;
                    long? previousSksNo = null;
                    DateTime? previousSksPlanned = null;
                    DateTime? previousSksReal = null;
                    string? previousBvNo = null;
                    bool previousMinorWork = false;
                    SksHistoryEntry[] previousSksHistory = Array.Empty<SksHistoryEntry>();
                    using (NpgsqlDataReader reader = selectStatusComm.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            statusOfActivityInDb = reader.IsDBNull(0) ? "" : reader.GetString(0);
                            projectStudyApprovedInDb = reader.IsDBNull(1) ? null : reader.GetDateTime(1);
                            studyApprovedInDb = reader.IsDBNull(2) ? null : reader.GetDateTime(2);
                            isPrivateInDb = reader.IsDBNull(3) ? false : reader.GetBoolean(3);
                            statusBeforeSuspendedInDb = reader.IsDBNull(4) ? null : reader.GetString(4);
                            previousSksNo = reader.IsDBNull(5) ? null : reader.GetInt64(5);
                            previousSksPlanned = reader.IsDBNull(6) ? null : reader.GetDateTime(6);
                            previousSksReal = reader.IsDBNull(7) ? null : reader.GetDateTime(7);
                            previousBvNo = reader.IsDBNull(8) ? null : reader.GetString(8);
                            previousMinorWork = !reader.IsDBNull(9) && reader.GetBoolean(9);
                            previousSksHistory = System.Text.Json.JsonSerializer.Deserialize<SksHistoryEntry[]>(reader.GetString(10)) ?? Array.Empty<SksHistoryEntry>();
                        }
                    }

                    // Never accept history supplied by a client as authoritative.
                    var properties = roadWorkActivityFeature.properties;
                    properties.sksHistory = previousSksHistory;
                    bool repeatSks = properties.repeatSksDate.HasValue;
                    if (repeatSks)
                    {
                        var nextDate = DateTime.SpecifyKind(properties.repeatSksDate!.Value.Date, DateTimeKind.Unspecified);
                        var previousDates = new List<DateTime>();
                        if (previousSksReal.HasValue) previousDates.Add(previousSksReal.Value.Date);
                        if (previousSksPlanned.HasValue) previousDates.Add(previousSksPlanned.Value.Date);
                        foreach (var entry in previousSksHistory)
                            if (DateTime.TryParseExact(entry.date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.None, out var historyDate)) previousDates.Add(historyDate.Date);
                        // The previous SKS can be approved while scheduling the next SKS.
                        // Only the already assigned session may be approved in the same request.
                        bool approvesPreviousSession = !previousSksReal.HasValue && previousSksPlanned.HasValue &&
                            properties.dateSksReal.HasValue &&
                            properties.dateSksReal.Value.Date == previousSksPlanned.Value.Date;
                        bool hasCurrentSession = previousSksNo.HasValue && previousSksNo.Value > 0 &&
                            (previousSksReal.HasValue || previousSksPlanned.HasValue);
                        if (previousMinorWork || properties.isMinorWork == true || string.IsNullOrWhiteSpace(previousBvNo) ||
                            (!hasCurrentSession && previousSksHistory.Length == 0) ||
                            (previousSksReal.HasValue && (!previousSksNo.HasValue || previousSksNo.Value <= 0)) ||
                            properties.sksNo != previousSksNo || properties.dateSksPlanned?.Date != previousSksPlanned?.Date ||
                            (!approvesPreviousSession && properties.dateSksReal?.Date != previousSksReal?.Date) ||
                            (previousDates.Count > 0 && nextDate <= previousDates.Max()) ||
                            nextDate < DateTime.Today)
                        {
                            roadWorkActivityFeature.errorMessage = "Erneute Traktandierung nicht möglich. Bitte laden Sie das Bauvorhaben neu und prüfen Sie die bisherige SKS-Sitzung sowie den neuen Termin.";
                            return Ok(roadWorkActivityFeature);
                        }
                        // Resolve the number from the configured date, never from the client.
                        using var nextSksCommand = pgConn.CreateCommand();
                        nextSksCommand.CommandText = @"SELECT DISTINCT sks_no FROM wtb_ssp_config_dates
                            WHERE date_type='SKS' AND planneddate::date=@date AND sks_no IS NOT NULL AND sks_no>0";
                        nextSksCommand.Parameters.AddWithValue("date", NpgsqlTypes.NpgsqlDbType.Date, nextDate);
                        var nextNumbers = new List<long>();
                        using (var reader = nextSksCommand.ExecuteReader())
                            while (reader.Read()) nextNumbers.Add(reader.GetInt64(0));
                        if (nextNumbers.Count != 1 || previousSksHistory.Any(x => x.number == nextNumbers[0] && x.date == nextDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)))
                        {
                            roadWorkActivityFeature.errorMessage = "Der neue SKS-Termin ist nicht eindeutig konfiguriert.";
                            return Ok(roadWorkActivityFeature);
                        }
                        // Preserve a confirmed previous meeting before assigning the new SKS.
                        DateTime? confirmedPreviousSks = previousSksReal ??
                            (approvesPreviousSession ? previousSksPlanned : null);
                        if (confirmedPreviousSks.HasValue && previousSksNo.HasValue)
                        {
                            string oldDate = confirmedPreviousSks.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                            if (!previousSksHistory.Any(x => x.number == previousSksNo.Value && x.date == oldDate))
                                properties.sksHistory = previousSksHistory.Append(new SksHistoryEntry { number = previousSksNo.Value, date = oldDate }).ToArray();
                        }
                        properties.roadWorkActivityNo = previousBvNo;
                        properties.sksNo = nextNumbers[0];
                        properties.dateSksPlanned = nextDate;
                        properties.dateSksReal = null;
                    }

                    bool firstTimePublished = false;
                    if (isPrivateInDb)
                        if (roadWorkActivityFeature.properties.isPrivate == null ||
                            !(bool)roadWorkActivityFeature.properties.isPrivate)
                            firstTimePublished = true;

                    if (firstTimePublished)
                    {
                        ActivityHistoryItem activityHistoryItem = new ActivityHistoryItem();
                        activityHistoryItem.uuid = Guid.NewGuid().ToString();
                        activityHistoryItem.changeDate = DateTime.Now;
                        activityHistoryItem.who = userFromDb.firstName + " " + userFromDb.lastName;
                        activityHistoryItem.what = "Bauvorhaben publiziert";
                        activityHistoryItem.userComment = "";

                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                            (uuid, uuid_roadwork_activity, changedate, who, what)
                            VALUES
                            (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", new Guid(activityHistoryItem.uuid));
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", activityHistoryItem.changeDate);
                        insertHistoryComm.Parameters.AddWithValue("who", activityHistoryItem.who);
                        insertHistoryComm.Parameters.AddWithValue("what", activityHistoryItem.what);

                        insertHistoryComm.ExecuteNonQuery();
                    }
                    
                    bool isResuming =
                        statusOfActivityInDb == "suspended" &&
                        roadWorkActivityFeature.properties.status != "suspended";

                    if (isResuming)
                    {
                        if (string.IsNullOrWhiteSpace(statusBeforeSuspendedInDb))
                        {
                            _logger.LogWarning("Roadwork activity {Uuid} is suspended but has no previous status.",
                                roadWorkActivityFeature.properties.uuid);
                            roadWorkActivityFeature = new RoadWorkActivityFeature();
                            roadWorkActivityFeature.errorMessage = "Der vorherige Status ist nicht gespeichert.";
                            return Ok(roadWorkActivityFeature);
                        }

                        roadWorkActivityFeature.properties.status = statusBeforeSuspendedInDb;
                    }

                    bool hasStatusChanged = false;
                    if (statusOfActivityInDb != null && statusOfActivityInDb.Length != 0)
                    {
                        hasStatusChanged = statusOfActivityInDb != roadWorkActivityFeature.properties.status;
                    }

                    if (projectStudyApprovedInDb == null
                                && roadWorkActivityFeature.properties.projectStudyApproved != null)
                    {
                        if (hasStatusChanged)
                        {
                            roadWorkActivityFeature.properties.projectStudyApproved = null;
                        }
                        else
                        {
                            if (roadWorkActivityFeature.properties.status != "coordinated")
                            {
                                roadWorkActivityFeature = new RoadWorkActivityFeature();
                                roadWorkActivityFeature.errorMessage = "SSP-37";
                                return Ok(roadWorkActivityFeature);
                            }
                            roadWorkActivityFeature.properties.status = "prestudy";
                            hasStatusChanged = true;
                        }
                    }

                    if (studyApprovedInDb == null
                                && roadWorkActivityFeature.properties.studyApproved != null)
                    {
                        if (hasStatusChanged)
                        {
                            roadWorkActivityFeature.properties.studyApproved = null;
                        }
                        else
                        {
                            roadWorkActivityFeature.properties.status = "coordinated";
                            hasStatusChanged = true;
                        }
                    }

                    if (hasStatusChanged &&
                        roadWorkActivityFeature.properties.status == "suspended" &&
                        string.IsNullOrWhiteSpace(roadWorkActivityFeature.properties.commentStartSuspended))
                    {
                        _logger.LogWarning("No reason was provided for suspending roadwork activity {Uuid}.",
                            roadWorkActivityFeature.properties.uuid);
                        roadWorkActivityFeature = new RoadWorkActivityFeature();
                        roadWorkActivityFeature.errorMessage = "Bitte geben Sie einen Grund für die Sistierung ein.";
                        return Ok(roadWorkActivityFeature);
                    }

                    if (hasStatusChanged && (bool)roadWorkActivityFeature.properties.isPrivate)
                    {
                        _logger.LogWarning("The process status of a private (draft) roadwork activity has been tried to change. " +
                                    "This is not allowed");
                        roadWorkActivityFeature = new RoadWorkActivityFeature();
                        roadWorkActivityFeature.errorMessage = "SSP-32";
                        return Ok(roadWorkActivityFeature);
                    }

                    if (hasStatusChanged &&
                        !_isStatusChangeAllowed(statusOfActivityInDb, roadWorkActivityFeature.properties.status))
                    {
                        _logger.LogWarning("User tried to change the status of a roadwork activity" +
                                    " in a way that is not allowed");
                        roadWorkActivityFeature = new RoadWorkActivityFeature();
                        roadWorkActivityFeature.errorMessage = "SSP-34";
                        return Ok(roadWorkActivityFeature);
                    }

                    NpgsqlCommand selectMainAttributeValues = pgConn.CreateCommand();
                    selectMainAttributeValues.CommandText = @"SELECT projectmanager,
                                    projecttype, name, section, costs
                                    FROM ""wtb_ssp_roadworkactivities""
                                    WHERE uuid=@uuid";
                    selectMainAttributeValues.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));

                    string projectManagerInDb = "";
                    string projectTypeInDb = "";
                    string nameInDb = "";
                    string sectionInDb = "";
                    decimal? costsInDb = null;
                    using (NpgsqlDataReader reader = selectMainAttributeValues.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            if (!reader.IsDBNull(0)) projectManagerInDb = reader.GetGuid(0).ToString();
                            if (!reader.IsDBNull(1)) projectTypeInDb = reader.GetString(1);
                            if (!reader.IsDBNull(2)) nameInDb = reader.GetString(2);
                            if (!reader.IsDBNull(3)) sectionInDb = reader.GetString(3);
                            if (!reader.IsDBNull(4)) costsInDb = reader.GetDecimal(4);
                        }
                    }

                    if (roadWorkActivityFeature.properties.projectManager.uuid != projectManagerInDb)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Die Projektleitung des Bauvorhabens wurde geändert.";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);
                        insertHistoryComm.ExecuteNonQuery();
                    }

                    if (roadWorkActivityFeature.properties.projectType != projectTypeInDb)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Der Projekttyp des Bauvorhabens wurde geändert.";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);
                        insertHistoryComm.ExecuteNonQuery();
                    }

                    if (roadWorkActivityFeature.properties.name != nameInDb)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Titel/Strasse des Bauvorhabens wurde geändert.";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);
                        insertHistoryComm.ExecuteNonQuery();
                    }

                    if (roadWorkActivityFeature.properties.section != sectionInDb)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Abschnitt des Bauvorhabens wurde geändert.";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);
                        insertHistoryComm.ExecuteNonQuery();
                    }

                    NpgsqlCommand selectInvolvedUsers = pgConn.CreateCommand();
                    selectInvolvedUsers.CommandText = @"SELECT participant
                                    FROM ""wtb_ssp_act_partic""
                                    WHERE road_act=@road_act_uuid";
                    selectInvolvedUsers.Parameters.AddWithValue("road_act_uuid", new Guid(roadWorkActivityFeature.properties.uuid));

                    List<string> involvedUsersUuidsFromDb = new List<string>();
                    using (NpgsqlDataReader reader = selectInvolvedUsers.ExecuteReader())
                        while (reader.Read())
                            if (!reader.IsDBNull(0)) involvedUsersUuidsFromDb.Add(reader.GetGuid(0).ToString());

                    bool involvedUsersHaveChanged = false;
                    if (involvedUsersUuidsFromDb.Count != roadWorkActivityFeature.properties.involvedUsers.Length)
                        involvedUsersHaveChanged = true;
                    else
                    {
                        foreach (User involvedUser in roadWorkActivityFeature.properties.involvedUsers)
                        {
                            if (!involvedUsersUuidsFromDb.Contains(involvedUser.uuid))
                            {
                                involvedUsersHaveChanged = true;
                                break;
                            }
                        }
                    }

                    if (involvedUsersHaveChanged)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Die Beteiligten des Bauvorhabens wurden geändert.";
                        insertHistoryComm.Parameters.AddWithValue("what", whatText);
                        insertHistoryComm.ExecuteNonQuery();
                    }

                    NpgsqlCommand updateComm = pgConn.CreateCommand();
                    updateComm.CommandText = @"UPDATE ""wtb_ssp_roadworkactivities""
                                    SET name=@name, projectmanager=@projectmanager, is_minor_work=@is_minor_work,
                                    traffic_agent=@traffic_agent, description=@description,
                                    comment=@comment, session_comment_1=@session_comment_1, session_comment_2=@session_comment_2, session_comment_3=@session_comment_3,
                                    section=@section, type=@type, projecttype=@projecttype, projectkind=@projectkind, working_title=@working_title,
                                    implementation_by_third=@implementation_by_third, overarching_measure=@overarching_measure, desired_year_from=@desired_year_from,
                                    desired_year_to=@desired_year_to, start_of_construction=@start_of_construction,
                                    end_of_construction=@end_of_construction, consult_due=@consult_due,
                                    last_modified=@last_modified, project_no=@project_no, roadworkactivity_no=@roadworkactivity_no,
                                    date_from=@date_from, date_optimum=@date_optimum, date_to=@date_to,
                                    costs=@costs, costs_type=@costs_type, status=@status,
                                    billing_address1=@billing_address1,
                                    billing_address2=@billing_address2, url=@url,
                                    in_internet=@in_internet, investment_no=@investment_no,
                                    date_sks_real=@date_sks_real, date_kap_real=@date_kap_real, date_oks_real=@date_oks_real,
                                    date_gl_tba=@date_gl_tba, date_gl_tba_real=@date_gl_tba_real, private=@private,
                                    date_accept=@date_accept, date_guarantee=@date_guarantee,
                                    is_study=@is_study, date_study_start=@date_study_start,
                                    date_study_end=@date_study_end,
                                    is_particip=@is_particip, date_particip_start=@date_particip_start,
                                    date_particip_end=@date_particip_end, is_plan_circ=@is_plan_circ,
                                    date_plan_circ_start=@date_plan_circ_start,
                                    date_plan_circ_end=@date_plan_circ_end,
                                    date_consult_start1=@date_consult_start1, date_consult_end1=@date_consult_end1,
                                    date_consult_start2=@date_consult_start2, date_consult_end2=@date_consult_end2,
                                    date_consult_close=@date_consult_close,
                                    date_report_start=@date_report_start,
                                    date_report_end=@date_report_end, date_report_close=@date_report_close,
                                    is_aggloprog=@is_aggloprog, is_traffic_regulation_required=@is_traffic_regulation_required,
                                    project_study_approved=@project_study_approved, date_prestudy_work_end=@date_prestudy_work_end, study_approved=@study_approved,
                                    oks_active=@oks_active, oks_active_last_modified=@oks_active_last_modified,strabako_no=@strabako_no,
                                    date_sks_planned=@date_sks_planned, sks_no=@sks_no,
                                    planned_tasks=@planned_tasks, constraints_dependencies=@constraints_dependencies, acquisition_planned=@acquisition_planned,
                                    -- Aggloprogramm
                                    part_of_aggloprogram=@part_of_aggloprogram, aggloprogram_link=@aggloprogram_link, aggloprogram_generation_text=@aggloprogram_generation,
                                    aggloprogram_measure_number=@aggloprogram_measure_number,
                                    aggloprogram_are_code=@aggloprogram_are_code, aggloprogram_are_description=@aggloprogram_are_description, 
                                    aggloprogram_due_date=@aggloprogram_due_date, aggloprogram_cost_total=@aggloprogram_cost_total,
                                    aggloprogram_cost_canton=@aggloprogram_cost_canton, aggloprogram_comment=@aggloprogram_comment,
                                    -- Vorstudie
                                    prestudy=@prestudy, prestudy_sks=@prestudy_sks, prestudy_duration=@prestudy_duration, prestudy_contractor=@prestudy_contractor,
                                    prestudy_detail=@prestudy_detail, prestudy_vk_er_confirmed=@prestudy_vk_er_confirmed, date_prestudy_vk_er_confirmed=@date_prestudy_vk_er_confirmed,
                                    prestudy_vk_er_number=@prestudy_vk_er_number,
                                    -- Betroffene Themen
                                    bus_stops_shelters_affected=@bus_stops_shelters_affected, structures_affected=@structures_affected, 
                                    roadDrainage_affected=@roadDrainage_affected, houseConnections_affected=@houseConnections_affected, 
                                    wasteFacilities_affected=@wasteFacilities_affected, technical_installations_affected=@technical_installations_affected,
                                    trees_affected=@trees_affected, street_furniture_affected=@street_furniture_affected, 
                                    urban_climate_affected=@urban_climate_affected, subject_to_depaving=@subject_to_depaving,
                                    pedestrians_cycling_affected=@pedestrians_cycling_affected, disability_equality_affected=@disability_equality_affected,
                                    -- Private betroffen
                                    private_entity_affected=@private_entity_affected, private_entity_extent=@private_entity_extent, 
                                    private_entity_requirements=@private_entity_requirements, private_entity_acquisition=@private_entity_acquisition, 
                                    private_entity_is_initiator=@private_entity_is_initiator,
                                    -- Provis (Abacus)
                                    erp_number=@erp_number,
                                    -- Ressourcen
                                    date_staff_resources_apr_confirmed=@date_staff_resources_apr_confirmed, staff_resources_apr_confirmed=@staff_resources_apr_confirmed, 
                                    cost_estimate_apr_confirmed=@cost_estimate_apr_confirmed, date_cost_estimate_apr_confirmed=@date_cost_estimate_apr_confirmed,
                                    -- Projektierungsauftrag
                                    core_drilling_contracted=@core_drilling_contracted, date_core_drilling_contracted=@date_core_drilling_contracted,
                                    quotes_requested=@quotes_requested, date_quotes_requested=@date_quotes_requested,
                                    quotes_reviewed=@quotes_reviewed, date_quotes_reviewed=@date_quotes_reviewed, 
                                    afm_checked=@afm_checked, date_afm_checked=@date_afm_checked,
                                    -- Ausgabengenehmigung und Ablage
                                    pre_reviewed_by_cf=@pre_reviewed_by_cf, date_pre_reviewed_by_cf=@date_pre_reviewed_by_cf,
                                    pre_reviewed_by_rd=@pre_reviewed_by_rd, date_pre_reviewed_by_rd=@date_pre_reviewed_by_rd,
                                    formally_approved=@formally_approved, date_formally_approved=@date_formally_approved,
                                    filed_in_fabasoft=@filed_in_fabasoft, date_filed_in_fabasoft=@date_filed_in_fabasoft,
                                    gis_updated=@gis_updated, date_gis_updated=@date_gis_updated,
                                    -- Dates
						            date_design_assignment_issued=@date_design_assignment_issued, date_apr_design_completion=@date_apr_design_completion,
                                    date_apr_construction_completion=@date_apr_construction_completion,
                                    date_prepare_edc_start=@date_prepare_edc_start,
                                    date_prepare_edc_end=@date_prepare_edc_end, date_handover_to_apk=@date_handover_to_apk, date_handover_to_apr=@date_handover_to_apr,
                                    date_request_design_budget=@date_request_design_budget, date_project_approval_start=@date_project_approval_start,
                                    date_project_approval_end=@date_project_approval_end, date_construction_budget_approval_start=@date_construction_budget_approval_start,
                                    date_construction_budget_approval_end=@date_construction_budget_approval_end, date_submission_start=@date_submission_start,
                                    date_submission_end=@date_submission_end, date_start_of_construction_real=@date_start_of_construction_real,
                                    date_end_of_construction_real=@date_end_of_construction_real, date_final_pavement_start=@date_final_pavement_start,
                                    date_final_pavement_end=@date_final_pavement_end, date_project_budget_finalized=@date_project_budget_finalized,
                                    road_condition=@road_condition, road_condition_date=@road_condition_date, road_condition_comment=@road_condition_comment, ";

                    if (costsInDb != roadWorkActivityFeature.properties.costs){
                        updateComm.CommandText += "costs_last_modified=@costs_last_modified, ";
                        updateComm.CommandText += "costs_last_modified_by=@costs_last_modified_by, ";
                    }

                    if (hasStatusChanged && !isResuming)
                    {
                        if (roadWorkActivityFeature.properties.status == "inconsult1")
                            updateComm.CommandText += "date_start_inconsult1=@date_start_inconsult1, ";
                        else if (roadWorkActivityFeature.properties.status == "inconsult2")
                            updateComm.CommandText += "date_start_inconsult2=@date_start_inconsult2, ";
                        else if (roadWorkActivityFeature.properties.status == "verified1")
                            updateComm.CommandText += "date_start_verified1=@date_start_verified1, ";
                        else if (roadWorkActivityFeature.properties.status == "verified2")
                            updateComm.CommandText += "date_start_verified2=@date_start_verified2, ";
                        else if (roadWorkActivityFeature.properties.status == "reporting")
                            updateComm.CommandText += "date_start_reporting=@date_start_reporting, ";
                        else if (roadWorkActivityFeature.properties.status == "suspended")
                        {
                            updateComm.CommandText += "date_start_suspended=@date_start_suspended, ";
                            updateComm.CommandText += "status_before_suspended=@status_before_suspended, ";
                            updateComm.CommandText += "comment_start_suspended=@comment_start_suspended, ";
                        }
                        else if (roadWorkActivityFeature.properties.status == "coordinated")
                            updateComm.CommandText += "date_start_coordinated=@date_start_coordinated, ";
                    }

                    // if we are going one step back (from status "verified1" to status "inconsult1")
                    // than delete timestamp:
                    if (statusOfActivityInDb == "verified1" &&
                            roadWorkActivityFeature.properties.status == "inconsult1")
                    {
                        updateComm.CommandText += "date_start_verified1=NULL, ";
                    }

                    // if we are going one step back (from status "verified2" to status "inconsult2")
                    // than delete timestamp:
                    if (statusOfActivityInDb == "verified2" &&
                            roadWorkActivityFeature.properties.status == "inconsult2")
                    {
                        updateComm.CommandText += "date_start_verified2=NULL, ";
                    }

                    // if we are going one step back (from status "coordinated" to status "reporting")
                    // than delete timestamp:
                    if (statusOfActivityInDb == "coordinated" &&
                            roadWorkActivityFeature.properties.status == "reporting")
                    {
                        updateComm.CommandText += "date_start_coordinated=NULL, ";
                    }

                    // Resume: restore the previous status and clear all suspension metadata.
                    if (isResuming)
                    {
                        updateComm.CommandText += "date_start_suspended=NULL, ";
                        updateComm.CommandText += "status_before_suspended=NULL, ";
                        updateComm.CommandText += "comment_start_suspended=NULL, ";
                    }

                    updateComm.CommandText += "geom=@geom WHERE uuid=@uuid";

                    updateComm.Parameters.AddWithValue("name", roadWorkActivityFeature.properties.name);
                    if (roadWorkActivityFeature.properties.projectManager.uuid != "")
                    {
                        updateComm.Parameters.AddWithValue("projectmanager",
                                new Guid(roadWorkActivityFeature.properties.projectManager.uuid));
                    }
                    else
                    {
                        updateComm.Parameters.AddWithValue("projectmanager", DBNull.Value);
                    }
                    if (roadWorkActivityFeature.properties.trafficAgent.uuid != "")
                    {
                        updateComm.Parameters.AddWithValue("traffic_agent",
                                new Guid(roadWorkActivityFeature.properties.trafficAgent.uuid));
                    }
                    else
                    {
                        updateComm.Parameters.AddWithValue("traffic_agent", DBNull.Value);
                    }
                    RoadWorkActivityMapper.AddParameters(updateComm.Parameters, roadWorkActivityFeature.properties);
                    updateComm.Parameters.AddWithValue("description", roadWorkActivityFeature.properties.description);
                    roadWorkActivityFeature.properties.lastModified = DateTime.Now;
                    updateComm.Parameters.AddWithValue("last_modified", roadWorkActivityFeature.properties.lastModified);
                    updateComm.Parameters.AddWithValue("date_from", roadWorkActivityFeature.properties.finishEarlyTo != null ? roadWorkActivityFeature.properties.finishEarlyTo : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_optimum", roadWorkActivityFeature.properties.finishOptimumTo != null ? roadWorkActivityFeature.properties.finishOptimumTo : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_to", roadWorkActivityFeature.properties.finishLateTo != null ? roadWorkActivityFeature.properties.finishLateTo : DBNull.Value);
                    updateComm.Parameters.AddWithValue("costs", roadWorkActivityFeature.properties.costs);
                    updateComm.Parameters.AddWithValue("costs_type", roadWorkActivityFeature.properties.costsType);
                    updateComm.Parameters.AddWithValue("status", roadWorkActivityFeature.properties.status);
                    updateComm.Parameters.AddWithValue("in_internet", roadWorkActivityFeature.properties.isInInternet);
                    updateComm.Parameters.AddWithValue("billing_address1", roadWorkActivityFeature.properties.billingAddress1);
                    updateComm.Parameters.AddWithValue("billing_address2", roadWorkActivityFeature.properties.billingAddress2);
                    updateComm.Parameters.AddWithValue("url", roadWorkActivityFeature.properties.url != null ? roadWorkActivityFeature.properties.url : DBNull.Value);
                    updateComm.Parameters.AddWithValue("investment_no", roadWorkActivityFeature.properties.investmentNo);
                    updateComm.Parameters.AddWithValue("date_sks_real", roadWorkActivityFeature.properties.dateSksReal != null ? roadWorkActivityFeature.properties.dateSksReal : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_sks_planned", roadWorkActivityFeature.properties.dateSksPlanned != null ? roadWorkActivityFeature.properties.dateSksPlanned : DBNull.Value);
                    updateComm.Parameters.AddWithValue("sks_no", roadWorkActivityFeature.properties.sksNo != null ? roadWorkActivityFeature.properties.sksNo : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_kap_real", roadWorkActivityFeature.properties.dateKapReal != null ? roadWorkActivityFeature.properties.dateKapReal : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_oks_real", roadWorkActivityFeature.properties.dateOksReal != null ? roadWorkActivityFeature.properties.dateOksReal : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_gl_tba", roadWorkActivityFeature.properties.dateGlTba != null ? roadWorkActivityFeature.properties.dateGlTba : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_gl_tba_real", roadWorkActivityFeature.properties.dateGlTbaReal != null ? roadWorkActivityFeature.properties.dateGlTbaReal : DBNull.Value);
                    updateComm.Parameters.AddWithValue("comment", roadWorkActivityFeature.properties.comment);
                    updateComm.Parameters.AddWithValue("session_comment_1", roadWorkActivityFeature.properties.sessionComment1);
                    updateComm.Parameters.AddWithValue("session_comment_2", roadWorkActivityFeature.properties.sessionComment2);
                    updateComm.Parameters.AddWithValue("session_comment_3", roadWorkActivityFeature.properties.sessionComment3);
                    updateComm.Parameters.AddWithValue("section", roadWorkActivityFeature.properties.section);
                    updateComm.Parameters.AddWithValue("type", roadWorkActivityFeature.properties.type);
                    updateComm.Parameters.AddWithValue("projecttype", roadWorkActivityFeature.properties.projectType == "" ?
                                            DBNull.Value : roadWorkActivityFeature.properties.projectType);
                    updateComm.Parameters.AddWithValue("projectkind", roadWorkActivityFeature.properties.projectKind == "" ?
                                            DBNull.Value : roadWorkActivityFeature.properties.projectKind);
                    updateComm.Parameters.AddWithValue("working_title", roadWorkActivityFeature.properties.workingTitle ?? (object)DBNull.Value);
                    updateComm.Parameters.AddWithValue("implementation_by_third", roadWorkActivityFeature.properties.implementationByThird);
                    updateComm.Parameters.AddWithValue("overarching_measure", roadWorkActivityFeature.properties.overarchingMeasure);
                    updateComm.Parameters.AddWithValue("desired_year_from", roadWorkActivityFeature.properties.desiredYearFrom);
                    updateComm.Parameters.AddWithValue("desired_year_to", roadWorkActivityFeature.properties.desiredYearTo);
                    updateComm.Parameters.AddWithValue("start_of_construction", roadWorkActivityFeature.properties.startOfConstruction != null ? roadWorkActivityFeature.properties.startOfConstruction : DBNull.Value);
                    updateComm.Parameters.AddWithValue("end_of_construction", roadWorkActivityFeature.properties.endOfConstruction != null ? roadWorkActivityFeature.properties.endOfConstruction : DBNull.Value);
                    // removed in #650
                    //updateComm.Parameters.AddWithValue("date_of_acceptance", roadWorkActivityFeature.properties.dateOfAcceptance != null ? roadWorkActivityFeature.properties.dateOfAcceptance : DBNull.Value);
                    updateComm.Parameters.AddWithValue("consult_due", roadWorkActivityFeature.properties.consultDue);
                    updateComm.Parameters.AddWithValue("project_no", roadWorkActivityFeature.properties.projectNo != null ? roadWorkActivityFeature.properties.projectNo : DBNull.Value);
                    updateComm.Parameters.AddWithValue("roadworkactivity_no", roadWorkActivityFeature.properties.roadWorkActivityNo != null ? roadWorkActivityFeature.properties.roadWorkActivityNo : DBNull.Value);
                    updateComm.Parameters.AddWithValue("private", roadWorkActivityFeature.properties.isPrivate);
                    updateComm.Parameters.AddWithValue("date_accept", roadWorkActivityFeature.properties.dateAccept != null ? roadWorkActivityFeature.properties.dateAccept : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_guarantee", roadWorkActivityFeature.properties.dateGuarantee != null ? roadWorkActivityFeature.properties.dateGuarantee : DBNull.Value);
                    updateComm.Parameters.AddWithValue("is_study", roadWorkActivityFeature.properties.isStudy);
                    updateComm.Parameters.AddWithValue("date_study_start", roadWorkActivityFeature.properties.dateStudyStart != null ? roadWorkActivityFeature.properties.dateStudyStart : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_study_end", roadWorkActivityFeature.properties.dateStudyEnd != null ? roadWorkActivityFeature.properties.dateStudyEnd : DBNull.Value);
                    updateComm.Parameters.AddWithValue("project_study_approved", roadWorkActivityFeature.properties.projectStudyApproved != null ? roadWorkActivityFeature.properties.projectStudyApproved : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_prestudy_work_end", roadWorkActivityFeature.properties.datePrestudyWorkEnd != null ? roadWorkActivityFeature.properties.datePrestudyWorkEnd : DBNull.Value);
                    updateComm.Parameters.AddWithValue("study_approved", roadWorkActivityFeature.properties.studyApproved != null ? roadWorkActivityFeature.properties.studyApproved : DBNull.Value);
                    // removed in #650
                    //updateComm.Parameters.AddWithValue("is_desire", roadWorkActivityFeature.properties.isDesire);
                    //updateComm.Parameters.AddWithValue("date_desire_start", roadWorkActivityFeature.properties.dateDesireStart != null ? roadWorkActivityFeature.properties.dateDesireStart : DBNull.Value);
                    //updateComm.Parameters.AddWithValue("date_desire_end", roadWorkActivityFeature.properties.dateDesireEnd != null ? roadWorkActivityFeature.properties.dateDesireEnd : DBNull.Value);
                    updateComm.Parameters.AddWithValue("is_particip", roadWorkActivityFeature.properties.isParticip);
                    updateComm.Parameters.AddWithValue("date_particip_start", roadWorkActivityFeature.properties.dateParticipStart != null ? roadWorkActivityFeature.properties.dateParticipStart : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_particip_end", roadWorkActivityFeature.properties.dateParticipEnd != null ? roadWorkActivityFeature.properties.dateParticipEnd : DBNull.Value);
                    updateComm.Parameters.AddWithValue("is_plan_circ", roadWorkActivityFeature.properties.isPlanCirc);
                    updateComm.Parameters.AddWithValue("date_plan_circ_start", roadWorkActivityFeature.properties.datePlanCircStart != null ? roadWorkActivityFeature.properties.datePlanCircStart : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_plan_circ_end", roadWorkActivityFeature.properties.datePlanCircEnd != null ? roadWorkActivityFeature.properties.datePlanCircEnd : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_consult_start1", roadWorkActivityFeature.properties.dateConsultStart1 != null ? roadWorkActivityFeature.properties.dateConsultStart1 : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_consult_end1", roadWorkActivityFeature.properties.dateConsultEnd1 != null ? roadWorkActivityFeature.properties.dateConsultEnd1 : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_consult_start2", roadWorkActivityFeature.properties.dateConsultStart2 != null ? roadWorkActivityFeature.properties.dateConsultStart2 : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_consult_end2", roadWorkActivityFeature.properties.dateConsultEnd2 != null ? roadWorkActivityFeature.properties.dateConsultEnd2 : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_consult_close", roadWorkActivityFeature.properties.dateConsultClose != null ? roadWorkActivityFeature.properties.dateConsultClose : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_report_start", roadWorkActivityFeature.properties.dateReportStart != null ? roadWorkActivityFeature.properties.dateReportStart : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_report_end", roadWorkActivityFeature.properties.dateReportEnd != null ? roadWorkActivityFeature.properties.dateReportEnd : DBNull.Value);
                    updateComm.Parameters.AddWithValue("date_report_close", roadWorkActivityFeature.properties.dateReportClose != null ? roadWorkActivityFeature.properties.dateReportClose : DBNull.Value);
                    // removed in #650
                    //updateComm.Parameters.AddWithValue("date_info_start", roadWorkActivityFeature.properties.dateInfoStart != null ? roadWorkActivityFeature.properties.dateInfoStart : DBNull.Value);
                    //updateComm.Parameters.AddWithValue("date_info_end", roadWorkActivityFeature.properties.dateInfoEnd != null ? roadWorkActivityFeature.properties.dateInfoEnd : DBNull.Value);
                    //updateComm.Parameters.AddWithValue("date_info_close", roadWorkActivityFeature.properties.dateInfoClose != null ? roadWorkActivityFeature.properties.dateInfoClose : DBNull.Value);
                    updateComm.Parameters.AddWithValue("is_aggloprog", roadWorkActivityFeature.properties.isAggloprog != null ? roadWorkActivityFeature.properties.isAggloprog : DBNull.Value);
                    updateComm.Parameters.AddWithValue("is_traffic_regulation_required", roadWorkActivityFeature.properties.isTrafficRegulationRequired != null ? roadWorkActivityFeature.properties.isTrafficRegulationRequired : DBNull.Value);
                    updateComm.Parameters.AddWithValue("oks_active", roadWorkActivityFeature.properties.isOksActive != null ? roadWorkActivityFeature.properties.isOksActive : DBNull.Value);
                    updateComm.Parameters.AddWithValue("strabako_no", roadWorkActivityFeature.properties.strabakoNo != null ? roadWorkActivityFeature.properties.strabakoNo : DBNull.Value);
                    if (costsInDb != roadWorkActivityFeature.properties.costs)
                    {
                        updateComm.Parameters.AddWithValue("costs_last_modified", DateTime.Now);
                        updateComm.Parameters.AddWithValue("costs_last_modified_by", new Guid(userFromDb.uuid));
                    }
                    updateComm.Parameters.AddWithValue("geom", roadWorkActivityPoly);
                    updateComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));

                    if (hasStatusChanged && !isResuming)
                    {
                        if (roadWorkActivityFeature.properties.status == "inconsult1")
                            updateComm.Parameters.AddWithValue("date_start_inconsult1", DateTime.Now);
                        else if (roadWorkActivityFeature.properties.status == "inconsult2")
                            updateComm.Parameters.AddWithValue("date_start_inconsult2", DateTime.Now);
                        else if (roadWorkActivityFeature.properties.status == "verified1")
                            updateComm.Parameters.AddWithValue("date_start_verified1", DateTime.Now);
                        else if (roadWorkActivityFeature.properties.status == "verified2")
                            updateComm.Parameters.AddWithValue("date_start_verified2", DateTime.Now);
                        else if (roadWorkActivityFeature.properties.status == "reporting")
                            updateComm.Parameters.AddWithValue("date_start_reporting", DateTime.Now);
                        else if (roadWorkActivityFeature.properties.status == "suspended")
                        {
                            updateComm.Parameters.AddWithValue("date_start_suspended", DateTime.Now);
                            updateComm.Parameters.AddWithValue("status_before_suspended", statusOfActivityInDb);
                            updateComm.Parameters.AddWithValue(
                                "comment_start_suspended",
                                roadWorkActivityFeature.properties.commentStartSuspended!.Trim());
                        }
                        else if (roadWorkActivityFeature.properties.status == "coordinated")
                            updateComm.Parameters.AddWithValue("date_start_coordinated", DateTime.Now);
                    }

                    updateComm.ExecuteNonQuery();
                    if (repeatSks)
                    {
                        using var historyCommand = pgConn.CreateCommand();
                        historyCommand.CommandText = @"UPDATE wtb_ssp_roadworkactivities SET sks_history=CAST(@history AS jsonb) WHERE uuid=@uuid";
                        historyCommand.Parameters.AddWithValue("history", System.Text.Json.JsonSerializer.Serialize(roadWorkActivityFeature.properties.sksHistory));
                        historyCommand.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));
                        historyCommand.ExecuteNonQuery();
                        roadWorkActivityFeature.properties.repeatSksDate = null;
                        using var auditCommand = pgConn.CreateCommand();
                        auditCommand.CommandText = @"INSERT INTO wtb_ssp_activities_history (uuid, uuid_roadwork_activity, changedate, who, what)
                            VALUES (@id, @activity, @changedate, @who, @what)";
                        auditCommand.Parameters.AddWithValue("id", Guid.NewGuid());
                        auditCommand.Parameters.AddWithValue("activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        auditCommand.Parameters.AddWithValue("changedate", DateTime.Now);
                        auditCommand.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        auditCommand.Parameters.AddWithValue("what", $"Erneut traktandiert: SKS {previousSksNo} ({(previousSksReal ?? previousSksPlanned):dd.MM.yyyy}) -> SKS {properties.sksNo} ({properties.dateSksPlanned:dd.MM.yyyy}). BV-Nr. unverändert.");
                        auditCommand.ExecuteNonQuery();
                    }

                    // Insert additional parameters
                    RoadWorkApprovals roadWorkApprovals = roadWorkActivityFeature.properties.approvals;
                    roadWorkApprovals.uuidRoadworkActivity = roadWorkActivityFeature.properties.uuid;
                    using (NpgsqlCommand command = RoadWorkApprovalsMapper.CreateInsertOrUpdateCommand(pgConn, roadWorkApprovals))
                    {
                        command.ExecuteNonQuery();
                    }

                    NpgsqlCommand deleteInvolvedUsersComm = pgConn.CreateCommand();
                    deleteInvolvedUsersComm.CommandText = @"DELETE FROM ""wtb_ssp_act_partic""
                                    WHERE road_act=@uuid";
                    deleteInvolvedUsersComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));
                    deleteInvolvedUsersComm.ExecuteNonQuery();

                    NpgsqlCommand insertInvolvedUsersComm;
                    foreach (User involvedUser in roadWorkActivityFeature.properties.involvedUsers)
                    {
                        insertInvolvedUsersComm = pgConn.CreateCommand();
                        insertInvolvedUsersComm.CommandText = @"INSERT INTO ""wtb_ssp_act_partic""
                                    VALUES(@uuid, @road_act, @participant)";
                        insertInvolvedUsersComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertInvolvedUsersComm.Parameters.AddWithValue("road_act", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertInvolvedUsersComm.Parameters.AddWithValue("participant", new Guid(involvedUser.uuid));
                        insertInvolvedUsersComm.ExecuteNonQuery();
                    }

                    if (hasStatusChanged)
                    {
                        NpgsqlCommand insertHistoryComm = pgConn.CreateCommand();
                        insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what)";

                        insertHistoryComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                        insertHistoryComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                        insertHistoryComm.Parameters.AddWithValue("changedate", DateTime.Now);
                        insertHistoryComm.Parameters.AddWithValue("who", userFromDb.firstName + " " + userFromDb.lastName);
                        string whatText = "Status des Bauvorhabens wurde geändert zu: ";
                        if (isResuming)
                        {
                            if (roadWorkActivityFeature.properties.status == "review")
                                whatText += "in Prüfung";
                            else if (roadWorkActivityFeature.properties.status == "inconsult1")
                                whatText += "in Bedarfsklärung-1";
                            else if (roadWorkActivityFeature.properties.status == "inconsult2")
                                whatText += "in Bedarfsklärung-2";
                            else if (roadWorkActivityFeature.properties.status == "verified1")
                                whatText += "verifiziert-1";
                            else if (roadWorkActivityFeature.properties.status == "verified2")
                                whatText += "verifiziert-2";
                            else if (roadWorkActivityFeature.properties.status == "reporting")
                                whatText += "in Stellungnahme";
                            else if (roadWorkActivityFeature.properties.status == "coordinated")
                                whatText += "koordiniert";
                            else
                                whatText += roadWorkActivityFeature.properties.status;

                            whatText += " (Sistierung aufgehoben)";
                        }
                        else if (roadWorkActivityFeature.properties.status == "review")
                            whatText += "in Prüfung";
                        else if (roadWorkActivityFeature.properties.status == "inconsult1")
                            whatText += "in Bedarfsklärung-1";
                        else if (roadWorkActivityFeature.properties.status == "inconsult2")
                            whatText += "in Bedarfsklärung-2";
                        else if (roadWorkActivityFeature.properties.status == "verified1")
                            whatText += "verifiziert-1";
                        else if (roadWorkActivityFeature.properties.status == "verified2")
                            whatText += "verifiziert-2";
                        else if (roadWorkActivityFeature.properties.status == "reporting")
                            whatText += "in Stellungnahme";
                        else if (roadWorkActivityFeature.properties.status == "coordinated")
                            whatText += "koordiniert";
                        else if (roadWorkActivityFeature.properties.status == "suspended")
                            whatText += "sistiert";
                        else
                            whatText += roadWorkActivityFeature.properties.status;

                        insertHistoryComm.Parameters.AddWithValue("what", whatText);

                        if (roadWorkActivityFeature.properties.status == "suspended")
                        {
                            insertHistoryComm.CommandText = @"INSERT INTO ""wtb_ssp_activities_history""
                                    (uuid, uuid_roadwork_activity, changedate, who, what, usercomment)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, @changedate, @who, @what, @usercomment)";
                            insertHistoryComm.Parameters.AddWithValue(
                                "usercomment",
                                roadWorkActivityFeature.properties.commentStartSuspended!.Trim());
                        }

                        insertHistoryComm.ExecuteNonQuery();

                        NpgsqlCommand updateActivityStatusComm = pgConn.CreateCommand();
                        updateActivityStatusComm.CommandText = @"UPDATE wtb_ssp_roadworkactivities
                                                    SET status=@status WHERE uuid=@uuid";
                        updateActivityStatusComm.Parameters.AddWithValue("status", roadWorkActivityFeature.properties.status);
                        updateActivityStatusComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivityFeature.properties.uuid));
                        updateActivityStatusComm.ExecuteNonQuery();

                        if (!isResuming &&
                            (roadWorkActivityFeature.properties.status == "inconsult1" ||
                             roadWorkActivityFeature.properties.status == "inconsult2" ||
                             roadWorkActivityFeature.properties.status == "reporting"))
                        {
                            foreach (String involvedNeedUuid in roadWorkActivityFeature.properties.roadWorkNeedsUuids)
                            {
                                NpgsqlCommand insertEmptyCommentsComm = pgConn.CreateCommand();
                                insertEmptyCommentsComm.CommandText = @"INSERT INTO ""wtb_ssp_activity_consult""
                                    (uuid, uuid_roadwork_activity, input_by, feedback_phase, feedback_given, uuid_roadwork_need, last_edit_by)
                                    VALUES
                                    (@uuid, @uuid_roadwork_activity, (SELECT orderer FROM wtb_ssp_roadworkneeds WHERE uuid = @uuid_roadwork_need), @feedback_phase, @feedback_given, @uuid_roadwork_need, @last_edit_by)";

                                insertEmptyCommentsComm.Parameters.AddWithValue("uuid", Guid.NewGuid());
                                insertEmptyCommentsComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));                                
                                insertEmptyCommentsComm.Parameters.AddWithValue("feedback_phase", roadWorkActivityFeature.properties.status);
                                insertEmptyCommentsComm.Parameters.AddWithValue("feedback_given", false);

                                insertEmptyCommentsComm.Parameters.AddWithValue("uuid_roadwork_need", new Guid(involvedNeedUuid));
                                insertEmptyCommentsComm.Parameters.AddWithValue("last_edit_by", new Guid(userFromDb.uuid));
                                

                                insertEmptyCommentsComm.ExecuteNonQuery();
                            }
                        }

                        if (roadWorkActivityFeature.properties.status == "verified1")
                        {
                            NpgsqlCommand updateNeedsStatusComm = pgConn.CreateCommand();
                            updateNeedsStatusComm.CommandText = @"UPDATE ""wtb_ssp_roadworkneeds""
                                                    SET status='verified1'
                                                    WHERE uuid IN
                                                    (SELECT n.uuid
                                                        FROM ""wtb_ssp_roadworkneeds"" n
                                                        LEFT JOIN ""wtb_ssp_activities_to_needs"" an ON an.uuid_roadwork_need = n.uuid
                                                        WHERE an.activityrelationtype='assignedneed'
                                                        AND an.uuid_roadwork_activity=@uuid_roadwork_activity)";
                            updateNeedsStatusComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                            updateNeedsStatusComm.ExecuteNonQuery();
                        }
                        else if (roadWorkActivityFeature.properties.status == "verified2")
                        {
                            NpgsqlCommand updateNeedsStatusComm = pgConn.CreateCommand();
                            updateNeedsStatusComm.CommandText = @"UPDATE ""wtb_ssp_roadworkneeds""
                                                    SET status='verified2'
                                                    WHERE uuid IN
                                                    (SELECT n.uuid
                                                        FROM ""wtb_ssp_roadworkneeds"" n
                                                        LEFT JOIN ""wtb_ssp_activities_to_needs"" an ON an.uuid_roadwork_need = n.uuid
                                                        WHERE an.activityrelationtype='assignedneed'
                                                        AND an.uuid_roadwork_activity=@uuid_roadwork_activity)";
                            updateNeedsStatusComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                            updateNeedsStatusComm.ExecuteNonQuery();
                        }
                        else
                        {
                            NpgsqlCommand updateNeedsStatusComm = pgConn.CreateCommand();
                            updateNeedsStatusComm.CommandText = @"UPDATE ""wtb_ssp_roadworkneeds""
                                                    SET status=@status
                                                    WHERE uuid IN
                                                    (SELECT n.uuid
                                                        FROM ""wtb_ssp_roadworkneeds"" n
                                                        LEFT JOIN ""wtb_ssp_activities_to_needs"" an ON an.uuid_roadwork_need = n.uuid
                                                        WHERE an.activityrelationtype='assignedneed'
                                                            AND an.uuid_roadwork_activity=@uuid_roadwork_activity)";
                            updateNeedsStatusComm.Parameters.AddWithValue("status", roadWorkActivityFeature.properties.status);
                            updateNeedsStatusComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityFeature.properties.uuid));
                            updateNeedsStatusComm.ExecuteNonQuery();
                        }

                    }

                    trans.Commit();

                }

            }
            catch (PostgresException ex) when (IsDuplicateRoadworkActivityNoViolation(ex))
            {
                _logger.LogWarning(ex, "Duplicate roadworkactivity_no while updating activity {Uuid}.",
                    roadWorkActivityFeature?.properties?.uuid);

                roadWorkActivityFeature = new RoadWorkActivityFeature();
                roadWorkActivityFeature.errorMessage = "Diese Bauvorhaben-Nr. ist bereits vergeben.";
                return Ok(roadWorkActivityFeature);
            }
            catch (Exception ex)
            {
                _logger.LogError(GetType().Name + ": " + ex.Message);
                roadWorkActivityFeature = new RoadWorkActivityFeature();
                roadWorkActivityFeature.errorMessage = "SSP-3";
                return Ok(roadWorkActivityFeature);
            }

            return Ok(roadWorkActivityFeature);
        }

        // PUT /roadworkactivity/registertrafficmanager/8b5286bc-f2b9...
        /// <summary>
        /// Sets the current user as the traffic manager of the
        /// rodwork activity with the given UUID. If the current user
        /// has not the role of a traffic manager, nothing is changed.
        /// </summary>
        /// <response code="200">
        /// Error message object. It has an errorMessage if there
        /// was an error. Else, the errorMessage part is empty.
        /// </response>
        [HttpPut]
        [Route("/Roadworkactivity/RegisterTrafficManager/")]
        [ProducesResponseType(typeof(ConstructionSiteFeature[]), 200)]
        public RoadWorkActivityFeature RegisterTrafficManager([FromBody] RoadWorkActivityFeature roadWorkActivity)
        {
            try
            {
                if (roadWorkActivity == null || roadWorkActivity.properties.uuid == null
                            || roadWorkActivity.properties.uuid.Trim() == "")
                {
                    _logger.LogWarning("No roadworkactivity received in register traffic manager operation.");
                    roadWorkActivity = new RoadWorkActivityFeature();
                    roadWorkActivity.errorMessage = "SSP-15";
                    return roadWorkActivity;
                }

                User userFromDb = LoginController.getAuthorizedUserFromDb(this.User, false);
                if (userFromDb == null || userFromDb.uuid == null || userFromDb.uuid.Trim() == "")
                {
                    _logger.LogWarning("User not found in register traffic manager operation.");
                    roadWorkActivity.errorMessage = "SSP-0";
                    return roadWorkActivity;
                }

                if (User.IsInRole("trafficmanager") || User.IsInRole("administrator"))
                {
                    using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                    {
                        pgConn.Open();
                        NpgsqlCommand updateComm = pgConn.CreateCommand();
                        updateComm.CommandText = @"UPDATE ""wtb_ssp_roadworkactivities""
                                        SET traffic_agent = @traffic_agent
                                        WHERE uuid = @uuid";
                        updateComm.Parameters.AddWithValue("traffic_agent", new Guid(userFromDb.uuid));
                        updateComm.Parameters.AddWithValue("uuid", new Guid(roadWorkActivity.properties.uuid));
                        updateComm.ExecuteNonQuery();
                        roadWorkActivity.properties.trafficAgent.uuid = userFromDb.uuid;
                        roadWorkActivity.properties.trafficAgent.firstName = userFromDb.firstName;
                        roadWorkActivity.properties.trafficAgent.lastName = userFromDb.lastName;
                        return roadWorkActivity;
                    }

                }
                return roadWorkActivity;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex.Message);
                roadWorkActivity.errorMessage = "SSP-3";
                return roadWorkActivity;
            }
        }


        // DELETE /roadworkactivity?uuid=...&deletereason=...
        [HttpDelete]
        [Authorize(Roles = "territorymanager,administrator")]
        public ActionResult<ErrorMessage> DeleteActivity(string uuid, string? deleteReason)
        {
            ErrorMessage errorResult = new ErrorMessage();

            try
            {
                if (uuid == null)
                    uuid = "";

                if (deleteReason == null)
                    deleteReason = "";

                uuid = uuid.ToLower().Trim();

                if (uuid == "")
                {
                    _logger.LogWarning("No uuid provided by user in delete roadwork activity process. " +
                                "Thus process is canceled, no roadwork activity is deleted.");
                    errorResult.errorMessage = "SSP-15";
                    return Ok(errorResult);
                }

                int countAffectedRows = 0;
                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {
                    pgConn.Open();


                    NpgsqlCommand selectPrivateStatusComm = pgConn.CreateCommand();
                    selectPrivateStatusComm.CommandText = @"SELECT private
                                    FROM ""wtb_ssp_roadworkactivities""
                                    WHERE uuid=@uuid";
                    selectPrivateStatusComm.Parameters.AddWithValue("uuid", new Guid(uuid));

                    bool isPrivate = false;

                    using (NpgsqlDataReader reader = selectPrivateStatusComm.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            isPrivate = reader.IsDBNull(0) ? false : reader.GetBoolean(0);
                        }
                    }

                    if (!isPrivate && deleteReason.Length < 1)
                    {
                        _logger.LogWarning("No reason for deletion provided by user in delete roadwork activity process. " +
                                    "Thus process is canceled, no roadwork activity is deleted.");
                        errorResult.errorMessage = "SSP-39";
                        return Ok(errorResult);
                    }

                    using (NpgsqlTransaction deleteTransAction = pgConn.BeginTransaction())
                    {
                        string revertNeedStatus = isPrivate ? "requirement" : "edited";

                        NpgsqlCommand updateComm = pgConn.CreateCommand();
                        updateComm.CommandText = @$"UPDATE ""wtb_ssp_roadworkneeds""
                                SET status='{revertNeedStatus}', delete_reason=@delete_reason
                                WHERE uuid IN
                                (SELECT n.uuid
                                    FROM ""wtb_ssp_roadworkneeds"" n
                                    LEFT JOIN ""wtb_ssp_activities_to_needs"" an ON an.uuid_roadwork_need = n.uuid
                                    WHERE an.uuid_roadwork_activity=@uuid_roadwork_activity)";
                        updateComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(uuid));
                        updateComm.Parameters.AddWithValue("delete_reason", deleteReason);
                        updateComm.ExecuteNonQuery();

                        NpgsqlCommand deleteDocumentsComm = pgConn.CreateCommand();
                        deleteDocumentsComm = pgConn.CreateCommand();
                        deleteDocumentsComm.CommandText = @"DELETE FROM ""wtb_ssp_documents""
                                WHERE roadworkactivity=@uuid";
                        deleteDocumentsComm.Parameters.AddWithValue("uuid", new Guid(uuid));
                        countAffectedRows = deleteDocumentsComm.ExecuteNonQuery();

                        NpgsqlCommand deleteActivityComm = pgConn.CreateCommand();
                        deleteActivityComm = pgConn.CreateCommand();
                        deleteActivityComm.CommandText = @"DELETE FROM ""wtb_ssp_roadworkactivities""
                                WHERE uuid=@uuid";
                        deleteActivityComm.Parameters.AddWithValue("uuid", new Guid(uuid));
                        countAffectedRows = deleteActivityComm.ExecuteNonQuery();

                        deleteTransAction.Commit();
                    }

                    pgConn.Close();
                }

                if (countAffectedRows == 1)
                {
                    return Ok();
                }

                _logger.LogError("Unknown error.");
                errorResult.errorMessage = "SSP-3";
                return Ok(errorResult);

            }
            catch (Exception ex)
            {
                _logger.LogError(ex.Message);
                errorResult.errorMessage = "SSP-3";
                return Ok(errorResult);
            }

        }

        // GET /collections/constructionsites/items/
        /// <summary>
        /// Retrieves a collection of all official road construction-sites
        /// of the City of Winterthur.
        /// </summary>
        /// <response code="200">
        /// The data is returned in an array of feature objects.
        /// </response>
        [HttpGet]
        [Route("/Collections/Constructionsites/Items/")]
        [ProducesResponseType(typeof(ConstructionSiteFeature[]), 200)]
        public async Task<ConstructionSiteFeature[]> GetConstructionSiteFeatures()
        {
            List<ConstructionSiteFeature> result = new List<ConstructionSiteFeature>();

            try
            {
                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {
                    await pgConn.OpenAsync();
                    NpgsqlCommand selectComm = pgConn.CreateCommand();
                    selectComm.CommandText = @"SELECT uuid, name, description, created, last_modified,
                                    date_from, date_to, geom
                                    FROM ""wtb_ssp_roadworkactivities""
                                    WHERE in_internet = true AND date_to > current_timestamp";

                    using (NpgsqlDataReader reader = await selectComm.ExecuteReaderAsync())
                    {
                        ConstructionSiteFeature constructionSite;
                        while (await reader.ReadAsync())
                        {
                            constructionSite = new ConstructionSiteFeature();
                            constructionSite.properties.uuid = reader.IsDBNull(0) ? "" : reader.GetGuid(0).ToString();
                            constructionSite.properties.name = reader.IsDBNull(1) ? "" : reader.GetString(1);
                            constructionSite.properties.description = reader.IsDBNull(2) ? "" : reader.GetString(2);
                            constructionSite.properties.created = reader.IsDBNull(3) ? DateTime.MinValue : reader.GetDateTime(3);
                            constructionSite.properties.lastModified = reader.IsDBNull(4) ? DateTime.MinValue : reader.GetDateTime(4);
                            constructionSite.properties.dateFrom = reader.IsDBNull(5) ? DateTime.MinValue : reader.GetDateTime(5);
                            constructionSite.properties.dateTo = reader.IsDBNull(6) ? DateTime.MinValue : reader.GetDateTime(6);
                            Polygon ntsPoly = reader.IsDBNull(7) ? Polygon.Empty : reader.GetValue(7) as Polygon;
                            constructionSite.geometry = new RoadworkPolygon(ntsPoly);
                            result.Add(constructionSite);
                        }
                        return result.ToArray();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex.Message);
                ConstructionSiteFeature errObj = new ConstructionSiteFeature();
                errObj.errorMessage = "Unknown critical error.";
                return new ConstructionSiteFeature[] { errObj };
            }
        }

        // GET /collections/constructionsites/items/638364
        /// <summary>
        /// Retrieves the official road construction-site of the City of Winterthur
        /// for the given UUID.
        /// </summary>
        /// <response code="200">
        /// The data is returned as a feature objects.
        /// </response>
        [HttpGet]
        [Route("/Collections/Constructionsites/Items/{uuid}")]
        [ProducesResponseType(typeof(ConstructionSiteFeature), 200)]
        public async Task<ConstructionSiteFeature> GetConstructionSiteFeature(string uuid)
        {
            ConstructionSiteFeature result = new ConstructionSiteFeature();

            if (uuid == null || uuid.Trim() == "")
            {
                result.errorMessage = "No UUID given.";
                return result;
            }

            try
            {
                using (NpgsqlConnection pgConn = new NpgsqlConnection(AppConfig.connectionString))
                {
                    await pgConn.OpenAsync();
                    NpgsqlCommand selectComm = pgConn.CreateCommand();
                    selectComm.CommandText = @"SELECT uuid, name, description, created, last_modified,
                                    date_from, date_to, geom
                                    FROM ""wtb_ssp_roadworkactivities""
                                    WHERE uuid=@uuid AND in_internet = true
                                            AND date_to > current_timestamp";
                    selectComm.Parameters.AddWithValue("uuid", new Guid(uuid));

                    using (NpgsqlDataReader reader = await selectComm.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            result = new ConstructionSiteFeature();
                            result.properties.uuid = reader.IsDBNull(0) ? "" : reader.GetGuid(0).ToString();
                            result.properties.name = reader.IsDBNull(1) ? "" : reader.GetString(1);
                            result.properties.description = reader.IsDBNull(2) ? "" : reader.GetString(2);
                            result.properties.created = reader.IsDBNull(3) ? DateTime.MinValue : reader.GetDateTime(3);
                            result.properties.lastModified = reader.IsDBNull(4) ? DateTime.MinValue : reader.GetDateTime(4);
                            result.properties.dateFrom = reader.IsDBNull(5) ? DateTime.MinValue : reader.GetDateTime(5);
                            result.properties.dateTo = reader.IsDBNull(6) ? DateTime.MinValue : reader.GetDateTime(6);
                            Polygon ntsPoly = reader.IsDBNull(7) ? Polygon.Empty : reader.GetValue(7) as Polygon;
                            result.geometry = new RoadworkPolygon(ntsPoly);
                            return result;
                        }
                        else
                        {
                            result.errorMessage = "No construction-site found for given uuid.";
                            return result;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex.Message);
                result.errorMessage = "Unknown critical error.";
                return result;
            }
        }


        private int _countAssingedNeedsOfActivity(NpgsqlConnection pgConn, string roadWorkActivityUuid)
        {
            int result = 0;
            NpgsqlCommand selectCountAssignedNeedsComm = pgConn.CreateCommand();
            selectCountAssignedNeedsComm.CommandText = @"SELECT count(*) FROM ""wtb_ssp_activities_to_needs""
                                                        WHERE uuid_roadwork_activity=@uuid_roadwork_activity
                                                        AND activityrelationtype='assignedneed'";
            selectCountAssignedNeedsComm.Parameters.AddWithValue("uuid_roadwork_activity", new Guid(roadWorkActivityUuid));

            using (NpgsqlDataReader reader = selectCountAssignedNeedsComm.ExecuteReader())
                if (reader.Read())
                    result = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);

            return result;
        }


        private string _generateProjectNo(NpgsqlConnection pgConn)
        {
            string projectNo = "";
            int countProjectNo = 1;
            int noOfRetries = 0;

            while (countProjectNo != 0 && noOfRetries < 10)
            {
                string projectNoTemp = Guid.NewGuid().ToString("N").Substring(0, 15);

                NpgsqlCommand selectCountAssignedNeedsComm = pgConn.CreateCommand();
                selectCountAssignedNeedsComm.CommandText = @"SELECT count(*) FROM ""wtb_ssp_roadworkactivities""
                                                            WHERE project_no=@project_no";
                selectCountAssignedNeedsComm.Parameters.AddWithValue("project_no", projectNoTemp);
                using (NpgsqlDataReader reader = selectCountAssignedNeedsComm.ExecuteReader())
                    if (reader.Read())
                        countProjectNo = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                if(countProjectNo == 0)
                    projectNo = projectNoTemp;
                noOfRetries++;
            }
            return projectNo;
        }

        private bool _isStatusChangeAllowed(string oldStatus, string newStatus)
        {
            if (oldStatus == "review")
            {
                if (newStatus == "review")
                    return false;
            }
            else if (oldStatus == "inconsult1")
            {
                if (newStatus == "inconsult1" ||
                    newStatus == "review")
                    return false;
            }
            else if (oldStatus == "inconsult2")
            {
                if (newStatus == "inconsult2" ||
                    newStatus == "review")
                    return false;
            }
            else if (oldStatus == "verified1")
            {
                if (newStatus == "review")
                    return false;
            }
            else if (oldStatus == "verified2")
            {
                if (newStatus == "review")
                    return false;
            }
            else if (oldStatus == "reporting")
            {
                if (newStatus != "coordinated" &&
                    newStatus != "suspended")
                    return false;
            }
            else if (oldStatus == "coordinated")
            {
                if (newStatus != "reporting" &&
                    newStatus != "suspended" &&
                    newStatus != "prestudy")
                    return false;
            }
            else if (oldStatus == "prestudy")
            {
                return false;
            }
            else if (oldStatus == "suspended")
            {
                // The exact target status is validated against status_before_suspended
                // in UpdateActivity.
                return newStatus != "suspended";
            }
            return true;
        }

        private static bool IsDuplicateRoadworkActivityNoViolation(PostgresException ex)
        {
            return ex.SqlState == "23505" &&
                (
                    string.Equals(ex.ConstraintName, "wtb_ssp_roadworkactivities_roadworkactivity_no_key", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(ex.ConstraintName, "wtb_ssp_roadworkactivities_roadworkactivity_no_uq", StringComparison.OrdinalIgnoreCase)
                    || (ex.Detail?.Contains("roadworkactivity_no", StringComparison.OrdinalIgnoreCase) ?? false)
                );
        }

    }
    
}
