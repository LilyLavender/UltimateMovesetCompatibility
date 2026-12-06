namespace CustomCharInfo.server.Models.DTOs
{
    public class FundingSettingsDto
    {
        public DateOnly? StartMonth { get; set; }
        public string? KofiUrl { get; set; }
    }

    public class FundingCostDto
    {
        public DateOnly EffectiveMonth { get; set; }
        public decimal AmountUsd { get; set; }
    }

    public class SupporterDto
    {
        public bool IsSupporter { get; set; }
    }

    public class FundingEntryDto
    {
        public DateOnly ReceivedOn { get; set; }
        public decimal AmountUsd { get; set; }
        public string? Note { get; set; }
    }
}
