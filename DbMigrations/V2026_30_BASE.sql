--
-- PostgreSQL database dump
--

-- Dumped from database version 17.5 (Debian 17.5-1.pgdg110+1)
-- Dumped by pg_dump version 17.5 (Debian 17.5-1.pgdg110+1)

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: wikis; Type: SCHEMA; Schema: -; Owner: -
--

CREATE SCHEMA wikis;


--
-- Name: report_type_enum; Type: TYPE; Schema: wikis; Owner: -
--

CREATE TYPE wikis.report_type_enum AS ENUM (
    'PRE_PROTOCOL',
    'PROTOCOL'
);


--
-- Name: get_year_seq_no(uuid, timestamp without time zone); Type: FUNCTION; Schema: wikis; Owner: -
--

CREATE FUNCTION wikis.get_year_seq_no(p_uuid uuid, p_created timestamp without time zone) RETURNS text
    LANGUAGE sql
    AS $$
WITH ranked AS (
  SELECT
    r.uuid,
    EXTRACT(YEAR FROM r.created) AS y,
    ROW_NUMBER() OVER (
      PARTITION BY EXTRACT(YEAR FROM r.created)
      ORDER BY r.created, r.uuid
    ) AS seq
  FROM wtb_ssp_roadworkactivities r
)
SELECT (y::int || '_' || seq)::text
FROM ranked
WHERE uuid = p_uuid
  AND y = EXTRACT(YEAR FROM p_created);
$$;


--
-- Name: next_sks_no(); Type: FUNCTION; Schema: wikis; Owner: -
--

CREATE FUNCTION wikis.next_sks_no() RETURNS bigint
    LANGUAGE plpgsql
    AS $$
DECLARE
  v_next bigint;
BEGIN
  SELECT COALESCE(MAX(sks_no), 1008) + 1
    INTO v_next
    FROM wtb_ssp_config_dates;

  RETURN v_next;
END;
$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: addresses; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.addresses (
    egaid integer NOT NULL,
    address character varying(80),
    geom postgis.geometry(Point,2056)
);


--
-- Name: wikis_pdb_projects; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wikis_pdb_projects (
    projekt_id integer NOT NULL,
    geom postgis.geometry(Geometry,2056),
    projektbezeichnung text,
    projektbereich text,
    projektobjekt text,
    verkehrsbehinderung text,
    dauervon date,
    dauerbis date,
    statusid integer,
    statusbezeichnung text,
    realbauausfuehrunganfang date,
    realbauausfuehrungende date,
    projektbemerkung text,
    massnahmen text,
    projektleitername text,
    projektleitervorname text,
    row_no bigint NOT NULL
);


--
-- Name: projekte_row_no_seq; Type: SEQUENCE; Schema: wikis; Owner: -
--

ALTER TABLE wikis.wikis_pdb_projects ALTER COLUMN row_no ADD GENERATED ALWAYS AS IDENTITY (
    SEQUENCE NAME wikis.projekte_row_no_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: wikis_import_excel; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wikis_import_excel (
    excel_row integer NOT NULL,
    excel_key text NOT NULL,
    a text,
    b text,
    c text,
    d text,
    e text,
    f text,
    g text,
    h text,
    i text,
    j text,
    k text,
    l text,
    m text,
    n text,
    o text,
    p text,
    q text,
    r text,
    s text,
    t text,
    u text,
    v text,
    w text,
    x text,
    y text,
    z text,
    aa text,
    ab text,
    ac text,
    ad text,
    ae text,
    af text,
    ag text,
    ah text,
    ai text,
    aj text,
    ak text,
    al text,
    am text,
    an text,
    ao text,
    ap text,
    aq text,
    ar text,
    "as" text,
    at text,
    au text,
    av text,
    aw text,
    ax text,
    ay text,
    az text,
    ba text,
    bb text,
    bc text,
    bd text,
    be text,
    bf text,
    bg text,
    bh text,
    bi text,
    bj text,
    bk text,
    bl text,
    bm text,
    bn text,
    bo text,
    bp text,
    bq text,
    br text,
    bs text,
    bt text,
    bu text,
    bv text,
    bw text,
    bx text,
    by text,
    bz text,
    ca text,
    cb text,
    cc text,
    cd text,
    ce text,
    cf text,
    cg text,
    ch text,
    ci text,
    cj text,
    red_columns text[] NOT NULL
);


--
-- Name: wikis_provis_projects_with_geoms; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wikis_provis_projects_with_geoms (
    id integer,
    projekt_nr text,
    bis_nr text,
    gvz_nr text,
    geom_centroid postgis.geometry(Geometry,2056),
    name text,
    status text,
    flags text,
    amt text,
    kreditsumme numeric,
    projekt_leiter text,
    projektstart_datum text,
    baubeginn_datum text,
    sperr_datum text,
    bauabnahme_datum text,
    bereich text,
    bemerkung text,
    geom_multipoint postgis.geometry
);


--
-- Name: wtb_ssp_act_partic; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_act_partic (
    uuid uuid NOT NULL,
    road_act uuid,
    participant uuid
);


--
-- Name: wtb_ssp_activities_history; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_activities_history (
    uuid uuid NOT NULL,
    uuid_roadwork_activity uuid,
    changedate timestamp without time zone,
    who character varying(80),
    what character varying(255),
    usercomment character varying(255)
);


--
-- Name: wtb_ssp_activities_to_needs; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_activities_to_needs (
    uuid uuid NOT NULL,
    uuid_roadwork_need uuid,
    uuid_roadwork_activity uuid,
    activityrelationtype character varying(40),
    is_primary boolean,
    time_factor numeric(5,0)
);


--
-- Name: wtb_ssp_activity_consult; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_activity_consult (
    uuid uuid NOT NULL,
    uuid_roadwork_activity uuid,
    uuid_roadwork_need uuid,
    last_edit date,
    last_edit_by uuid,
    input_by uuid,
    orderer_feedback character varying(30),
    orderer_feedback_text character varying(40000),
    manager_feedback character varying(40000),
    decline boolean,
    valuation numeric(1,0),
    feedback_phase character varying(40),
    feedback_given boolean
);


--
-- Name: wtb_ssp_activity_organisations; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_activity_organisations (
    uuid_roadwork_activity uuid NOT NULL,
    uuid_organisationalunit uuid NOT NULL,
    role text NOT NULL,
    source text DEFAULT 'Excel'::text NOT NULL,
    CONSTRAINT wtb_ssp_activity_organisations_role_check CHECK ((role = ANY (ARRAY['Initiator'::text, 'Participant'::text]))),
    CONSTRAINT wtb_ssp_activity_organisations_source_check CHECK ((source = 'Excel'::text))
);


--
-- Name: wtb_ssp_activity_responsibilities; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_activity_responsibilities (
    uuid uuid NOT NULL,
    uuid_roadwork_activity uuid,
    uuid_organisationalunit uuid,
    uuid_user uuid,
    responsibility_type character varying(40),
    phase character varying(40),
    sort_order smallint,
    person_name text
);


--
-- Name: wtb_ssp_activityrelationtypes; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_activityrelationtypes (
    code character varying(40) NOT NULL,
    name character varying(80)
);


--
-- Name: wtb_ssp_config_dates; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_config_dates (
    date_type character varying(10),
    planneddate date,
    acceptance_1 text DEFAULT '-'::text,
    attachments text DEFAULT 'Keine'::text,
    misc_items text DEFAULT 'Keine'::text,
    sks_no bigint,
    present_user_ids text DEFAULT ''::text,
    distribution_user_ids text DEFAULT ''::text,
    report_type wikis.report_type_enum DEFAULT 'PRE_PROTOCOL'::wikis.report_type_enum NOT NULL,
    location text DEFAULT 'Stadt Winterthur, Departement Bau und Mobilität, Tiefbauamt, Superblock
Pionierstrasse 7 (Sitzungszimmer SZ Public B001 PION5)'::text,
    time_window text DEFAULT '10:30-12:00'::text,
    chairperson text DEFAULT 'Stefan Gahler, TBA APK (Leitung Planung & Koordination)'::text,
    minute_taker text DEFAULT 'Tobias Juaon / Abteilung Planung und Koordination (APK)'::text
);


--
-- Name: wtb_ssp_configuration; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_configuration (
    min_area_size numeric(3,0),
    max_area_size numeric(10,0)
);


--
-- Name: wtb_ssp_costs; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_costs (
    uuid uuid NOT NULL,
    roadworkneed uuid,
    costs numeric(20,2),
    project_type character varying(80),
    costs_comment character varying(255),
    erp_number character varying(40)
);


--
-- Name: wtb_ssp_documents; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_documents (
    uuid uuid NOT NULL,
    filename character varying(255),
    roadworkneed uuid,
    roadworkactivity uuid,
    document bytea
);


--
-- Name: wtb_ssp_events; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_events (
    uuid uuid NOT NULL,
    name character varying(80),
    created timestamp without time zone,
    last_modified timestamp without time zone,
    date_from date,
    date_to date,
    editable boolean,
    geom postgis.geometry(Polygon,2056)
);


--
-- Name: wtb_ssp_journal_entries_sort_order_seq; Type: SEQUENCE; Schema: wikis; Owner: -
--

CREATE SEQUENCE wikis.wtb_ssp_journal_entries_sort_order_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: wtb_ssp_journal_entries; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_journal_entries (
    uuid uuid NOT NULL,
    uuid_roadwork_activity uuid,
    content character varying(2048),
    created date,
    last_modified date,
    created_by uuid,
    sort_order bigint DEFAULT nextval('wikis.wtb_ssp_journal_entries_sort_order_seq'::regclass)
);


--
-- Name: wtb_ssp_managementareas; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_managementareas (
    uuid uuid NOT NULL,
    name character varying(80),
    color_fill character varying(25),
    color_stroke character varying(25),
    manager uuid,
    substitute_manager uuid,
    geom postgis.geometry(Polygon,2056)
);


--
-- Name: wtb_ssp_organisationalunits; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_organisationalunits (
    uuid uuid NOT NULL,
    name character varying(80),
    abbreviation character varying(10),
    is_civil_eng boolean
);


--
-- Name: wtb_ssp_priorities; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_priorities (
    code character varying(40) NOT NULL,
    name character varying(80)
);


--
-- Name: wtb_ssp_projecttypes; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_projecttypes (
    code character varying(40) NOT NULL,
    name character varying(80),
    is_minor_work boolean DEFAULT false NOT NULL
);


--
-- Name: wtb_ssp_roadwork_approvals; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_roadwork_approvals (
    uuid uuid NOT NULL,
    uuid_roadwork_activity uuid,
    uuid_roadwork_need uuid,
    approval_required boolean,
    strg_approval_required boolean,
    bafu_approval_required boolean,
    lsv_approval_required boolean,
    ssv_approval_required boolean,
    wwg_approval_required boolean,
    eri_approval_required boolean,
    pbg_approval_required boolean,
    ebg_approval_required boolean,
    awel_approval_required boolean,
    esti_approval_required boolean,
    other_approval_required boolean,
    other_approval_details character varying(255),
    CONSTRAINT wtb_ssp_roadwork_approvals_exactly_one_parent_chk CHECK ((((uuid_roadwork_activity IS NOT NULL) AND (uuid_roadwork_need IS NULL)) OR ((uuid_roadwork_activity IS NULL) AND (uuid_roadwork_need IS NOT NULL))))
);


--
-- Name: wtb_ssp_roadworkactivities; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_roadworkactivities (
    uuid uuid NOT NULL,
    name character varying(255),
    projectmanager uuid,
    traffic_agent uuid,
    description text,
    project_no character varying(80),
    comment text,
    section character varying(255),
    type character varying(80),
    projecttype character varying(40),
    overarching_measure boolean,
    desired_year_from numeric(4,0),
    desired_year_to numeric(4,0),
    prestudy boolean,
    created timestamp without time zone,
    last_modified timestamp without time zone,
    date_from date,
    date_optimum date,
    date_to date,
    start_of_construction date,
    end_of_construction date,
    consult_due date,
    costs numeric(20,2),
    costs_type character varying(40),
    status character varying(40),
    in_internet boolean,
    billing_address1 character varying(80),
    billing_address2 character varying(80),
    pdb_fid bigint,
    strabako_no character varying(40),
    investment_no bigint,
    date_sks date,
    date_sks_real date,
    date_kap date,
    date_kap_real date,
    date_oks date,
    date_oks_real date,
    date_gl_tba date,
    date_gl_tba_real date,
    date_planned date,
    date_accept date,
    date_guarantee date,
    is_study boolean,
    date_study_start date,
    date_study_end date,
    project_study_approved date,
    study_approved date,
    is_particip boolean,
    date_particip_start date,
    date_particip_end date,
    is_plan_circ boolean,
    date_plan_circ_start date,
    date_plan_circ_end date,
    date_consult_start1 date,
    date_consult_end1 date,
    date_consult_start2 date,
    date_consult_end2 date,
    date_consult_close date,
    date_report_start date,
    date_report_end date,
    date_report_close date,
    is_aggloprog boolean,
    private boolean,
    date_start_inconsult1 timestamp without time zone,
    date_start_verified1 timestamp without time zone,
    date_start_inconsult2 timestamp without time zone,
    date_start_verified2 timestamp without time zone,
    date_start_reporting timestamp without time zone,
    date_start_suspended timestamp without time zone,
    date_start_coordinated timestamp without time zone,
    url character varying(2048),
    oks_active boolean,
    costs_last_modified timestamp without time zone,
    costs_last_modified_by uuid,
    geom postgis.geometry(Polygon,2056),
    projectkind character varying(255),
    date_sks_planned date,
    session_comment_1 text DEFAULT 'Keine Informationen'::text,
    session_comment_2 text DEFAULT 'Keine Informationen'::text,
    roadworkactivity_no character varying(80),
    is_traffic_regulation_required boolean DEFAULT false NOT NULL,
    sks_no bigint,
    prestudy_sks boolean,
    oks_active_last_modified date,
    part_of_aggloprogram boolean,
    aggloprogram_are_code character varying(40),
    aggloprogram_are_description character varying(255),
    aggloprogram_due_date date,
    aggloprogram_cost_total numeric(20,2),
    aggloprogram_cost_canton numeric(20,2),
    bus_stops_shelters_affected boolean,
    structures_affected boolean,
    roaddrainage_affected boolean,
    houseconnections_affected boolean,
    wastefacilities_affected boolean,
    technical_installations_affected boolean,
    trees_affected boolean,
    street_furniture_affected boolean,
    urban_climate_affected boolean,
    subject_to_depaving boolean,
    pedestrians_cycling_affected boolean,
    disability_equality_affected boolean,
    private_entity_affected boolean,
    private_entity_extent character varying(255),
    private_entity_requirements character varying(255),
    erp_number text,
    date_staff_resources_apr_confirmed date,
    date_cost_estimate_apr_confirmed date,
    core_drilling_contracted boolean,
    quotes_requested boolean,
    quotes_reviewed boolean,
    afm_checked boolean,
    pre_reviewed_by_cf boolean,
    pre_reviewed_by_rd boolean,
    formally_approved boolean,
    filed_in_fabasoft boolean,
    gis_updated boolean,
    planned_tasks character varying(255),
    constraints_dependencies character varying(255),
    acquisition_planned character varying(40),
    aggloprogram_link character varying(255),
    prestudy_duration character varying(80),
    prestudy_contractor character varying(255),
    prestudy_detail character varying(255),
    date_prestudy_vk_er_confirmed date,
    prestudy_vk_er_number bigint,
    private_entity_acquisition boolean,
    private_entity_is_initiator boolean,
    working_title character varying(255),
    implementation_by_third boolean,
    date_design_assignment_issued date,
    date_apr_design_completion date,
    date_apr_construction_completion date,
    date_quotes_requested date,
    date_quotes_reviewed date,
    date_prepare_edc_start date,
    date_prepare_edc_end date,
    date_handover_to_apk date,
    date_handover_to_apr date,
    date_request_design_budget date,
    date_project_approval_start date,
    date_project_approval_end date,
    date_construction_budget_approval_start date,
    date_construction_budget_approval_end date,
    date_submission_start date,
    date_submission_end date,
    date_start_of_construction_real date,
    date_end_of_construction_real date,
    date_final_pavement_start date,
    date_final_pavement_end date,
    date_project_budget_finalized date,
    status_before_suspended character varying(50),
    comment_start_suspended text,
    aggloprogram_measure_number character varying(40) DEFAULT ''::character varying NOT NULL,
    aggloprogram_comment character varying(2048) DEFAULT ''::character varying NOT NULL,
    staff_resources_apr_confirmed boolean,
    cost_estimate_apr_confirmed boolean,
    date_core_drilling_contracted date,
    date_afm_checked date,
    date_pre_reviewed_by_cf date,
    date_pre_reviewed_by_rd date,
    date_formally_approved date,
    date_filed_in_fabasoft date,
    date_gis_updated date,
    prestudy_vk_er_confirmed boolean,
    road_condition numeric(1,0),
    road_condition_date date,
    road_condition_comment text,
    session_comment_3 text,
    is_minor_work boolean DEFAULT false,
    sks_history jsonb DEFAULT '[]'::jsonb NOT NULL,
    aggloprogram_generation_text character varying(20),
    aggloprogram_generation integer,
    date_prestudy_work_end date
);


--
-- Name: wtb_ssp_roadworkneeds; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_roadworkneeds (
    uuid uuid NOT NULL,
    name character varying(255),
    orderer uuid,
    created timestamp without time zone,
    last_modified timestamp without time zone,
    finish_early_to date,
    finish_optimum_to date,
    finish_late_to date,
    priority character varying(40),
    status character varying(40),
    description text,
    note_of_area_man character varying(255),
    area_man_note_date date,
    area_man_of_note uuid,
    relevance numeric(2,0),
    private boolean,
    section character varying(255),
    comment text,
    url character varying(2048),
    overarching_measure boolean,
    desired_year_from numeric(4,0),
    desired_year_to numeric(4,0),
    has_sponge_city_meas boolean,
    is_sponge_1_1 boolean,
    is_sponge_1_2 boolean,
    is_sponge_1_3 boolean,
    is_sponge_1_4 boolean,
    is_sponge_1_5 boolean,
    is_sponge_1_6 boolean,
    is_sponge_1_7 boolean,
    is_sponge_1_8 boolean,
    is_sponge_2_1 boolean,
    is_sponge_2_2 boolean,
    is_sponge_2_3 boolean,
    is_sponge_2_4 boolean,
    is_sponge_2_5 boolean,
    is_sponge_2_6 boolean,
    is_sponge_2_7 boolean,
    is_sponge_3_1 boolean,
    is_sponge_3_2 boolean,
    is_sponge_3_3 boolean,
    is_sponge_4_1 boolean,
    is_sponge_4_2 boolean,
    is_sponge_5_1 boolean,
    delete_reason character varying(255),
    still_relevant boolean,
    feedback_given boolean,
    decline boolean,
    geom postgis.geometry(Polygon,2056),
    construction_duration_days integer,
    acquisition_planned character varying(40),
    is_minor_work boolean DEFAULT false NOT NULL
);


--
-- Name: wtb_ssp_users; Type: TABLE; Schema: wikis; Owner: -
--

CREATE TABLE wikis.wtb_ssp_users (
    uuid uuid NOT NULL,
    last_name character varying(80),
    first_name character varying(80),
    e_mail character varying(80) NOT NULL,
    pwd character varying(80),
    org_unit uuid,
    role_view boolean,
    role_projectmanager boolean,
    role_eventmanager boolean,
    role_orderer boolean,
    role_trafficmanager boolean,
    role_territorymanager boolean,
    role_administrator boolean,
    pref_table_view boolean,
    active boolean,
    last_login_attempt timestamp without time zone,
    is_distribution_list boolean DEFAULT false NOT NULL,
    is_participant_list boolean DEFAULT false NOT NULL,
    work_area text DEFAULT '-'::text,
    is_distribution_list_minor_work boolean DEFAULT false NOT NULL,
    is_participant_list_minor_work boolean DEFAULT false NOT NULL
);


--
-- Name: addresses addresses_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.addresses
    ADD CONSTRAINT addresses_pkey PRIMARY KEY (egaid);


--
-- Name: wikis_pdb_projects projekte_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wikis_pdb_projects
    ADD CONSTRAINT projekte_pkey PRIMARY KEY (row_no);


--
-- Name: wikis_import_excel wikis_import_excel_20261124_excel_key_key; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wikis_import_excel
    ADD CONSTRAINT wikis_import_excel_20261124_excel_key_key UNIQUE (excel_key);


--
-- Name: wikis_import_excel wikis_import_excel_20261124_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wikis_import_excel
    ADD CONSTRAINT wikis_import_excel_20261124_pkey PRIMARY KEY (excel_row);


--
-- Name: wtb_ssp_act_partic wtb_ssp_act_partic_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_act_partic
    ADD CONSTRAINT wtb_ssp_act_partic_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_activities_history wtb_ssp_activities_history_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activities_history
    ADD CONSTRAINT wtb_ssp_activities_history_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_activities_to_needs wtb_ssp_activities_to_needs_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activities_to_needs
    ADD CONSTRAINT wtb_ssp_activities_to_needs_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_activity_consult wtb_ssp_activity_consult_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_consult
    ADD CONSTRAINT wtb_ssp_activity_consult_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_activity_organisations wtb_ssp_activity_organisations_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_organisations
    ADD CONSTRAINT wtb_ssp_activity_organisations_pkey PRIMARY KEY (uuid_roadwork_activity, uuid_organisationalunit, role, source);


--
-- Name: wtb_ssp_activity_responsibilities wtb_ssp_activity_responsibilities_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_responsibilities
    ADD CONSTRAINT wtb_ssp_activity_responsibilities_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_activityrelationtypes wtb_ssp_activityrelationtypes_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activityrelationtypes
    ADD CONSTRAINT wtb_ssp_activityrelationtypes_pkey PRIMARY KEY (code);


--
-- Name: wtb_ssp_costs wtb_ssp_costs_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_costs
    ADD CONSTRAINT wtb_ssp_costs_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_documents wtb_ssp_documents_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_documents
    ADD CONSTRAINT wtb_ssp_documents_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_events wtb_ssp_events_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_events
    ADD CONSTRAINT wtb_ssp_events_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_journal_entries wtb_ssp_journal_entries_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_journal_entries
    ADD CONSTRAINT wtb_ssp_journal_entries_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_managementareas wtb_ssp_managementareas_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_managementareas
    ADD CONSTRAINT wtb_ssp_managementareas_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_organisationalunits wtb_ssp_organisationalunits_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_organisationalunits
    ADD CONSTRAINT wtb_ssp_organisationalunits_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_priorities wtb_ssp_priorities_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_priorities
    ADD CONSTRAINT wtb_ssp_priorities_pkey PRIMARY KEY (code);


--
-- Name: wtb_ssp_projecttypes wtb_ssp_projecttypes_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_projecttypes
    ADD CONSTRAINT wtb_ssp_projecttypes_pkey PRIMARY KEY (code);


--
-- Name: wtb_ssp_roadwork_approvals wtb_ssp_roadwork_approvals_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadwork_approvals
    ADD CONSTRAINT wtb_ssp_roadwork_approvals_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_roadworkactivities wtb_ssp_roadworkactivities_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkactivities
    ADD CONSTRAINT wtb_ssp_roadworkactivities_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_roadworkneeds wtb_ssp_roadworkneeds_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkneeds
    ADD CONSTRAINT wtb_ssp_roadworkneeds_pkey PRIMARY KEY (uuid);


--
-- Name: wtb_ssp_users wtb_ssp_users_e_mail_key; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_users
    ADD CONSTRAINT wtb_ssp_users_e_mail_key UNIQUE (e_mail);


--
-- Name: wtb_ssp_users wtb_ssp_users_pkey; Type: CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_users
    ADD CONSTRAINT wtb_ssp_users_pkey PRIMARY KEY (uuid);


--
-- Name: activity_organisations_one_excel_initiator; Type: INDEX; Schema: wikis; Owner: -
--

CREATE UNIQUE INDEX activity_organisations_one_excel_initiator ON wikis.wtb_ssp_activity_organisations USING btree (uuid_roadwork_activity) WHERE ((role = 'Initiator'::text) AND (source = 'Excel'::text));


--
-- Name: addresses_geom_index; Type: INDEX; Schema: wikis; Owner: -
--

CREATE INDEX addresses_geom_index ON wikis.addresses USING gist (geom);


--
-- Name: projekte_projektid_idx; Type: INDEX; Schema: wikis; Owner: -
--

CREATE INDEX projekte_projektid_idx ON wikis.wikis_pdb_projects USING btree (projekt_id);


--
-- Name: wtb_ssp_config_dates_sks_no_date_type_uidx; Type: INDEX; Schema: wikis; Owner: -
--

CREATE UNIQUE INDEX wtb_ssp_config_dates_sks_no_date_type_uidx ON wikis.wtb_ssp_config_dates USING btree (sks_no, date_type);


--
-- Name: wtb_ssp_events_index; Type: INDEX; Schema: wikis; Owner: -
--

CREATE INDEX wtb_ssp_events_index ON wikis.wtb_ssp_events USING gist (geom);


--
-- Name: wtb_ssp_managementareas_index; Type: INDEX; Schema: wikis; Owner: -
--

CREATE INDEX wtb_ssp_managementareas_index ON wikis.wtb_ssp_managementareas USING gist (geom);


--
-- Name: wtb_ssp_roadworkactivities_index; Type: INDEX; Schema: wikis; Owner: -
--

CREATE INDEX wtb_ssp_roadworkactivities_index ON wikis.wtb_ssp_roadworkactivities USING gist (geom);


--
-- Name: wtb_ssp_roadworkactivities_roadworkactivity_no_key; Type: INDEX; Schema: wikis; Owner: -
--

CREATE UNIQUE INDEX wtb_ssp_roadworkactivities_roadworkactivity_no_key ON wikis.wtb_ssp_roadworkactivities USING btree (roadworkactivity_no) WHERE ((roadworkactivity_no IS NOT NULL) AND ((roadworkactivity_no)::text <> ''::text));


--
-- Name: wtb_ssp_roadworkneeds_index; Type: INDEX; Schema: wikis; Owner: -
--

CREATE INDEX wtb_ssp_roadworkneeds_index ON wikis.wtb_ssp_roadworkneeds USING gist (geom);


--
-- Name: wtb_ssp_act_partic wtb_ssp_act_partic_participant_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_act_partic
    ADD CONSTRAINT wtb_ssp_act_partic_participant_fkey FOREIGN KEY (participant) REFERENCES wikis.wtb_ssp_users(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_act_partic wtb_ssp_act_partic_road_act_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_act_partic
    ADD CONSTRAINT wtb_ssp_act_partic_road_act_fkey FOREIGN KEY (road_act) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activities_to_needs wtb_ssp_activities_to_needs_activityrelationtype_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activities_to_needs
    ADD CONSTRAINT wtb_ssp_activities_to_needs_activityrelationtype_fkey FOREIGN KEY (activityrelationtype) REFERENCES wikis.wtb_ssp_activityrelationtypes(code) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activities_to_needs wtb_ssp_activities_to_needs_uuid_roadwork_activity_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activities_to_needs
    ADD CONSTRAINT wtb_ssp_activities_to_needs_uuid_roadwork_activity_fkey FOREIGN KEY (uuid_roadwork_activity) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activities_to_needs wtb_ssp_activities_to_needs_uuid_roadwork_need_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activities_to_needs
    ADD CONSTRAINT wtb_ssp_activities_to_needs_uuid_roadwork_need_fkey FOREIGN KEY (uuid_roadwork_need) REFERENCES wikis.wtb_ssp_roadworkneeds(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activity_consult wtb_ssp_activity_consult_input_by_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_consult
    ADD CONSTRAINT wtb_ssp_activity_consult_input_by_fkey FOREIGN KEY (input_by) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_activity_consult wtb_ssp_activity_consult_uuid_roadwork_activity_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_consult
    ADD CONSTRAINT wtb_ssp_activity_consult_uuid_roadwork_activity_fkey FOREIGN KEY (uuid_roadwork_activity) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activity_organisations wtb_ssp_activity_organisations_uuid_organisationalunit_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_organisations
    ADD CONSTRAINT wtb_ssp_activity_organisations_uuid_organisationalunit_fkey FOREIGN KEY (uuid_organisationalunit) REFERENCES wikis.wtb_ssp_organisationalunits(uuid);


--
-- Name: wtb_ssp_activity_organisations wtb_ssp_activity_organisations_uuid_roadwork_activity_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_organisations
    ADD CONSTRAINT wtb_ssp_activity_organisations_uuid_roadwork_activity_fkey FOREIGN KEY (uuid_roadwork_activity) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activity_responsibilities wtb_ssp_activity_responsibilities_uuid_organisationalunit_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_responsibilities
    ADD CONSTRAINT wtb_ssp_activity_responsibilities_uuid_organisationalunit_fkey FOREIGN KEY (uuid_organisationalunit) REFERENCES wikis.wtb_ssp_organisationalunits(uuid);


--
-- Name: wtb_ssp_activity_responsibilities wtb_ssp_activity_responsibilities_uuid_roadwork_activity_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_responsibilities
    ADD CONSTRAINT wtb_ssp_activity_responsibilities_uuid_roadwork_activity_fkey FOREIGN KEY (uuid_roadwork_activity) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_activity_responsibilities wtb_ssp_activity_responsibilities_uuid_user_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_activity_responsibilities
    ADD CONSTRAINT wtb_ssp_activity_responsibilities_uuid_user_fkey FOREIGN KEY (uuid_user) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_costs wtb_ssp_costs_roadworkneed_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_costs
    ADD CONSTRAINT wtb_ssp_costs_roadworkneed_fkey FOREIGN KEY (roadworkneed) REFERENCES wikis.wtb_ssp_roadworkneeds(uuid);


--
-- Name: wtb_ssp_documents wtb_ssp_documents_roadworkactivity_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_documents
    ADD CONSTRAINT wtb_ssp_documents_roadworkactivity_fkey FOREIGN KEY (roadworkactivity) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid);


--
-- Name: wtb_ssp_documents wtb_ssp_documents_roadworkneed_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_documents
    ADD CONSTRAINT wtb_ssp_documents_roadworkneed_fkey FOREIGN KEY (roadworkneed) REFERENCES wikis.wtb_ssp_roadworkneeds(uuid);


--
-- Name: wtb_ssp_journal_entries wtb_ssp_journal_entries_created_by_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_journal_entries
    ADD CONSTRAINT wtb_ssp_journal_entries_created_by_fkey FOREIGN KEY (created_by) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_managementareas wtb_ssp_managementareas_manager_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_managementareas
    ADD CONSTRAINT wtb_ssp_managementareas_manager_fkey FOREIGN KEY (manager) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_managementareas wtb_ssp_managementareas_substitute_manager_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_managementareas
    ADD CONSTRAINT wtb_ssp_managementareas_substitute_manager_fkey FOREIGN KEY (substitute_manager) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_roadwork_approvals wtb_ssp_roadwork_approvals_uuid_roadwork_activity_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadwork_approvals
    ADD CONSTRAINT wtb_ssp_roadwork_approvals_uuid_roadwork_activity_fkey FOREIGN KEY (uuid_roadwork_activity) REFERENCES wikis.wtb_ssp_roadworkactivities(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_roadwork_approvals wtb_ssp_roadwork_approvals_uuid_roadwork_need_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadwork_approvals
    ADD CONSTRAINT wtb_ssp_roadwork_approvals_uuid_roadwork_need_fkey FOREIGN KEY (uuid_roadwork_need) REFERENCES wikis.wtb_ssp_roadworkneeds(uuid) ON DELETE CASCADE;


--
-- Name: wtb_ssp_roadworkactivities wtb_ssp_roadworkactivities_costs_last_modified_by_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkactivities
    ADD CONSTRAINT wtb_ssp_roadworkactivities_costs_last_modified_by_fkey FOREIGN KEY (costs_last_modified_by) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_roadworkactivities wtb_ssp_roadworkactivities_projectmanager_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkactivities
    ADD CONSTRAINT wtb_ssp_roadworkactivities_projectmanager_fkey FOREIGN KEY (projectmanager) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_roadworkactivities wtb_ssp_roadworkactivities_projecttype_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkactivities
    ADD CONSTRAINT wtb_ssp_roadworkactivities_projecttype_fkey FOREIGN KEY (projecttype) REFERENCES wikis.wtb_ssp_projecttypes(code);


--
-- Name: wtb_ssp_roadworkactivities wtb_ssp_roadworkactivities_traffic_agent_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkactivities
    ADD CONSTRAINT wtb_ssp_roadworkactivities_traffic_agent_fkey FOREIGN KEY (traffic_agent) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_roadworkneeds wtb_ssp_roadworkneeds_area_man_of_note_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkneeds
    ADD CONSTRAINT wtb_ssp_roadworkneeds_area_man_of_note_fkey FOREIGN KEY (area_man_of_note) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_roadworkneeds wtb_ssp_roadworkneeds_orderer_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkneeds
    ADD CONSTRAINT wtb_ssp_roadworkneeds_orderer_fkey FOREIGN KEY (orderer) REFERENCES wikis.wtb_ssp_users(uuid);


--
-- Name: wtb_ssp_roadworkneeds wtb_ssp_roadworkneeds_priority_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_roadworkneeds
    ADD CONSTRAINT wtb_ssp_roadworkneeds_priority_fkey FOREIGN KEY (priority) REFERENCES wikis.wtb_ssp_priorities(code);


--
-- Name: wtb_ssp_users wtb_ssp_users_org_unit_fkey; Type: FK CONSTRAINT; Schema: wikis; Owner: -
--

ALTER TABLE ONLY wikis.wtb_ssp_users
    ADD CONSTRAINT wtb_ssp_users_org_unit_fkey FOREIGN KEY (org_unit) REFERENCES wikis.wtb_ssp_organisationalunits(uuid);


--
-- PostgreSQL database dump complete
--

