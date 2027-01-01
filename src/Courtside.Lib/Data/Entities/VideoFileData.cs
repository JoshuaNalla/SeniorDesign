using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SeniorDesign.Data.Entities;

public class VideoFileData
{
    [Key]
    public int File_ID { get; set; }

    public double Length_s { get; set; }
    public int resolutionWidth { get; set; }
    public int resolutionHeight { get; set; }
    public double FrameRate { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public double Size_KB { get; set; }
    public string FileType { get; set; } = string.Empty;

    [ForeignKey(nameof(Motion))]
    public int Motion_ID { get; set; }

    public MotionData Motion { get; set; } = null!;
}
