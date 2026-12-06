using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CustomCharInfo.server.Models
{
    public class FundingSettings
    {
        public const int SingleId = 1;

        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int FundingSettingsId { get; set; }

        public DateOnly? StartMonth { get; set; }

        [MaxLength(255)]
        public string? KofiUrl { get; set; }
    }

    public class FundingMonthlyCost
    {
        public int FundingMonthlyCostId { get; set; }

        public DateOnly EffectiveMonth { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal AmountUsd { get; set; }
    }

    public class FundingEntry
    {
        public int FundingEntryId { get; set; }

        public DateOnly ReceivedOn { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal AmountUsd { get; set; }

        [MaxLength(255)]
        public string? Note { get; set; }

        public int Source { get; set; }

        [MaxLength(64)]
        public string? KofiPaymentId { get; set; }

        [MaxLength(450)]
        public string? CreatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
