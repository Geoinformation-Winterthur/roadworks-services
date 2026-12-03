// <copyright company="Geoinformation Winterthur">
//      Author: Edgar Butwilowski
//      Copyright (c) Geoinformation Winterthur. All rights reserved.
// </copyright>
namespace roadwork_portal_service.Model;

public class RoadWorkNeedProperties
{
    public string uuid { get; set; } = "";
    public string name { get; set; } = "";
    public string? analysisManagementArea { get; set; }
    public string? analysisManagementManager { get; set; }
    public bool? analysisDataIncluded { get; set; }
    public User orderer { get; set; } = new User();
    public RoadWorkApprovals approvals { get; set; } = new RoadWorkApprovals();
    public DateTime created { get; set; } = DateTime.MinValue;
    public DateTime? lastModified { get; set; }
    public DateTime finishEarlyTo { get; set; } = DateTime.MinValue;
    public DateTime finishOptimumTo { get; set; } = DateTime.MinValue;
    public DateTime finishLateTo { get; set; } = DateTime.MinValue;
    public Priority priority { get; set; } = new Priority();
    public string status { get; set; } = "";
    public Costs[]? costs { get; set; }
    public string activityRelationType { get; set; } = "";    
    public string description { get; set; } = "";
    public string roadWorkActivityUuid { get; set; } = "";
    public bool isEditingAllowed { get; set; } = false;
    public string noteOfAreaManager { get; set; } = "";
    public DateTime areaManagerNoteDate { get; set; } = DateTime.MinValue;
    public User areaManagerOfNote { get; set; } = new User();
    public bool isPrivate { get; set; } = false;
    public string section { get; set; } = "";
    public string comment { get; set; } = "";
    public string url { get; set; } = "";
    public bool overarchingMeasure { get; set; } = false;
    public int? desiredYearFrom { get; set; }
    public int? desiredYearTo { get; set; }
    public DocumentAttributes[]? documentAtts { get; set; }
    public bool hasSpongeCityMeasures { get; set; } = false;
    public string[]? spongeCityMeasures { get; set; }
    public string? deleteReason { get; set; }
    public bool? isPrimary { get; set; }
    public bool? stillRelevant { get; set; }
    public bool? feedbackGiven { get; set; }
    public bool? decline { get; set; }
    public int? constructionDurationDays { get; set; } // Added in 2026.4 (#608)
    public string? acquisitionPlanned { get; set; } = "NO"; // Valid values: YES, NO, MAYBE (#609, 2026.4)

    // Minor Work - Marks if this is a need of normal type (Bedarf, value: false) or of type small work (Kleinmassnahme, value: true) #706 / #708
    public bool? isMinorWork { get; set; } = false;
}

