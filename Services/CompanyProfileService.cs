using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Models;

namespace RealEstateCRM.Services
{
    public interface ICompanyProfileService
    {
        Task<CompanyProfileBrandingDto> GetBrandingAsync();
        Task<CompanyProfileDto> GetAsync();
        Task<CompanyProfileDto> UpdateAsync(CompanyProfileUpsertDto dto);
    }

    public class CompanyProfileService : ICompanyProfileService
    {
        private readonly RealEstateDbContext _db;

        public CompanyProfileService(RealEstateDbContext db)
        {
            _db = db;
        }

        public async Task<CompanyProfileBrandingDto> GetBrandingAsync()
        {
            var p = await _db.CompanyProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
            if (p == null)
            {
                return new CompanyProfileBrandingDto { BrandName = "PropEdge Realty", CompanyName = "PropEdge Realty Advisors" };
            }

            return new CompanyProfileBrandingDto
            {
                BrandName = p.BrandName,
                CompanyName = p.CompanyName,
                Tagline = p.Tagline,
                ReraRegNo = p.ReraRegNo,
                LogoContentType = p.LogoContentType,
                LogoBase64 = string.IsNullOrWhiteSpace(p.LogoBase64) ? null : p.LogoBase64,
                FaviconContentType = p.FaviconContentType,
                FaviconBase64 = string.IsNullOrWhiteSpace(p.FaviconBase64) ? null : p.FaviconBase64,
            };
        }

        public async Task<CompanyProfileDto> GetAsync()
        {
            var p = await _db.CompanyProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1)
                ?? new CompanyProfile { Id = 1, BrandName = "PropEdge Realty", CompanyName = "PropEdge Realty Advisors" };

            return ToDto(p);
        }

        public async Task<CompanyProfileDto> UpdateAsync(CompanyProfileUpsertDto dto)
        {
            var p = await _db.CompanyProfiles.FirstOrDefaultAsync(x => x.Id == 1);
            if (p == null)
            {
                p = new CompanyProfile { Id = 1 };
                _db.CompanyProfiles.Add(p);
            }

            p.BrandName = dto.BrandName?.Trim() ?? string.Empty;
            p.CompanyName = dto.CompanyName?.Trim() ?? string.Empty;
            p.Tagline = dto.Tagline?.Trim() ?? string.Empty;
            p.ReraRegNo = dto.ReraRegNo?.Trim() ?? string.Empty;
            p.Gstin = dto.Gstin?.Trim() ?? string.Empty;
            p.Address = dto.Address?.Trim() ?? string.Empty;
            p.ContactNumber = dto.ContactNumber?.Trim() ?? string.Empty;
            p.Email = dto.Email?.Trim() ?? string.Empty;
            p.Website = dto.Website?.Trim() ?? string.Empty;
            p.BankName = dto.BankName?.Trim() ?? string.Empty;
            p.AccountNumber = dto.AccountNumber?.Trim() ?? string.Empty;
            p.IfscCode = dto.IfscCode?.Trim() ?? string.Empty;
            p.BranchName = dto.BranchName?.Trim() ?? string.Empty;
            p.SignatoryName = dto.SignatoryName?.Trim() ?? string.Empty;
            p.SignatoryMobile = dto.SignatoryMobile?.Trim() ?? string.Empty;
            p.Jurisdiction = dto.Jurisdiction?.Trim() ?? string.Empty;
            p.TermsConditionsJson = JsonSerializer.Serialize(dto.Terms ?? new List<CompanyProfileTermDto>());

            if (dto.RemoveLogo)
            {
                p.LogoBase64 = string.Empty;
                p.LogoContentType = string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(dto.LogoBase64))
            {
                p.LogoBase64 = dto.LogoBase64.Trim();
                p.LogoContentType = dto.LogoContentType?.Trim() ?? "image/png";
            }

            if (dto.RemoveFavicon)
            {
                p.FaviconBase64 = string.Empty;
                p.FaviconContentType = string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(dto.FaviconBase64))
            {
                p.FaviconBase64 = dto.FaviconBase64.Trim();
                p.FaviconContentType = dto.FaviconContentType?.Trim() ?? "image/png";
            }

            p.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return ToDto(p);
        }

        private static CompanyProfileDto ToDto(CompanyProfile p)
        {
            List<CompanyProfileTermDto> terms;
            try
            {
                terms = string.IsNullOrWhiteSpace(p.TermsConditionsJson)
                    ? new List<CompanyProfileTermDto>()
                    : JsonSerializer.Deserialize<List<CompanyProfileTermDto>>(p.TermsConditionsJson) ?? new();
            }
            catch
            {
                terms = new List<CompanyProfileTermDto>();
            }

            return new CompanyProfileDto
            {
                BrandName = p.BrandName,
                CompanyName = p.CompanyName,
                Tagline = p.Tagline,
                ReraRegNo = p.ReraRegNo,
                Gstin = p.Gstin,
                LogoContentType = p.LogoContentType,
                LogoBase64 = string.IsNullOrWhiteSpace(p.LogoBase64) ? null : p.LogoBase64,
                FaviconContentType = p.FaviconContentType,
                FaviconBase64 = string.IsNullOrWhiteSpace(p.FaviconBase64) ? null : p.FaviconBase64,
                Address = p.Address,
                ContactNumber = p.ContactNumber,
                Email = p.Email,
                Website = p.Website,
                BankName = p.BankName,
                AccountNumber = p.AccountNumber,
                IfscCode = p.IfscCode,
                BranchName = p.BranchName,
                SignatoryName = p.SignatoryName,
                SignatoryMobile = p.SignatoryMobile,
                Jurisdiction = p.Jurisdiction,
                Terms = terms,
                UpdatedAt = p.UpdatedAt,
            };
        }
    }
}
