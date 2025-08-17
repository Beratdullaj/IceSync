using System.ComponentModel.DataAnnotations.Schema;

namespace IceSync.Models;

public class Workflow
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int WorkflowId { get; set; }
    public string? WorkflowName { get; set; }
    public bool IsActive { get; set; }
    public string MultiExecBehavior { get; set; }
}
