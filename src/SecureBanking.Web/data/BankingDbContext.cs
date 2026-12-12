using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace SecureBanking.Web.Data;

public sealed class BankingDbContext(DbContextOptions<BankingDbContext> options)
    : IdentityDbContext(options);
