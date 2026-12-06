using System.ComponentModel.DataAnnotations;

namespace CustomCharInfo.server.Models
{
    public class Dependency
    {
        [Key]
        public int DependencyId { get; set; }

        [Required, MaxLength(32)]
        public string Name { get; set; }

        [Required]
        public string DownloadLink { get; set; }

        [MaxLength(255)]
        public string? LogoUrl { get; set; }

        [MaxLength(64)]
        public string? Icon { get; set; }

        public ICollection<MovesetDependency> MovesetDependencies { get; set; }
    }
}
