using Griffy.Domain.Assets;
using Griffy.Domain.Participants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Griffy.Infrastructure.Persistence.Configurations;

internal sealed class ParticipantConfiguration : IEntityTypeConfiguration<Participant>
{
    public void Configure(EntityTypeBuilder<Participant> builder)
    {
        builder.ToTable("participants");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.DisplayName).HasMaxLength(40).IsRequired();
        builder.Property(p => p.FullName).HasMaxLength(120);
        builder.Property(p => p.AdminNotes).HasMaxLength(2000);
        builder.Property(p => p.PlatformIds).IsRequired();
        builder.HasIndex(p => p.DisplayName).IsUnique();
        builder.HasOne<Asset>().WithMany().HasForeignKey(p => p.PhotoAssetId).OnDelete(DeleteBehavior.SetNull);
        builder.OwnsMany(p => p.Identities, identity =>
        {
            identity.ToTable("participant_identities");
            identity.WithOwner().HasForeignKey("ParticipantId");
            identity.HasKey(i => i.Id);
            identity.Property(i => i.Id).ValueGeneratedNever();
            identity.Property(i => i.Value).HasMaxLength(64).IsRequired();
        });
        builder.Navigation(p => p.Identities).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
