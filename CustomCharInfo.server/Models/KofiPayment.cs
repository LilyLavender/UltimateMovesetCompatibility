using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CustomCharInfo.server.Models
{
    public class KofiPayment
    {
        public int KofiPaymentId { get; set; }

        [MaxLength(64)]
        public string MessageId { get; set; } = "";

        [MaxLength(64)]
        public string? KofiTransactionId { get; set; }

        public DateTime Timestamp { get; set; }

        [MaxLength(32)]
        public string Type { get; set; } = "";

        [MaxLength(255)]
        public string? FromName { get; set; }

        [MaxLength(2000)]
        public string? Message { get; set; }

        [Column(TypeName = "numeric(10,2)")]
        public decimal Amount { get; set; }

        [MaxLength(8)]
        public string Currency { get; set; } = "";

        public bool IsSubscription { get; set; }

        public bool IsPublic { get; set; }

        public int Status { get; set; }

        public DateTime ReceivedAt { get; set; }
    }
}
