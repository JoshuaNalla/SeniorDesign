using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SeniorDesign.Data.Entities;

public class MotionData
{
    [Key]
    public int Motion_ID { get; set; }

    public double IncomingBallSpeed_m_s { get; set; }
    public double OutgoingBallSpeed_m_s { get; set; }

    [ForeignKey(nameof(Session))]
    public int Session_ID { get; set; }

    public SessionData Session { get; set; } = null!;
}
