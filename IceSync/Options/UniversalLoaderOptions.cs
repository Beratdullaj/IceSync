namespace IceSync.Options;

public class UniversalLoaderOptions
{
    public string BaseUrl { get; set; } = "";
    public string AuthPath { get; set; } = "/authenticate";
    public string WorkflowsPath { get; set; } = "/workflows";
    public string RunWorkflowPathTemplate { get; set; } = "/workflows/{workflowId}/run";

    public string ApiCompanyId { get; set; } = "";
    public string ApiUserId { get; set; } = "";
    public string ApiUserSecret { get; set; } = "";

    public int TokenSkewSeconds { get; set; } = 60;
}
