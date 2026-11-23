using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMOzem.Core.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CRMOzem.DataAccess.Seeders
{
    /// <summary>
    /// Başlangıç kullanıcıları — YALNIZCA veritabanında hiç kullanıcı yokken
    /// (ilk kurulum) çalışır.
    ///
    /// Eskiden her açılışta "bu kullanıcı adı yoksa oluştur" yapıyordu: şifre
    /// değiştirmek kalıcıydı ama bu hesaplardan biri silinirse bir sonraki
    /// açılışta "ozem123" ile geri geliyordu. Artık kurulu sistemde hiçbir
    /// hesap kendiliğinden oluşmaz.
    ///
    /// İlk kurulum şifresi: appsettings "Seed:IlkSifre" (yoksa "ozem123").
    /// İlk girişten sonra Yönetim → Kullanıcılar → Şifre Güvenliği ile değiştirin.
    /// </summary>
    public class UserSeeder
    {
        public static async Task SeedUsersAsync(IServiceProvider serviceProvider)
        {
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if (userManager.Users.Any()) return;   // kurulu sistem — dokunma

            var config = serviceProvider.GetService<IConfiguration>();
            var ilkSifre = config?["Seed:IlkSifre"];
            if (string.IsNullOrWhiteSpace(ilkSifre)) ilkSifre = "ozem123";

            var users = new List<(string UserName, string FullName, string Email, string PhoneNumber, string Title, string Role)>
            {
                ("admin", "Admin", "admin@ozemmedikal.com", "000-000-0000", "Yönetici", "Yönetici"),
                ("yonetici", "Yönetici", "yonetici@ozemmedikal.com", "111-111-1111", "Genel Müdür", "Yönetici"),
                ("muhasebe", "Muhasebe", "muhasebe@ozemmedikal.com", "222-222-2222", "Muhasebe Uzmanı", "Muhasebe"),
                ("finans", "Finans", "finans@ozemmedikal.com", "333-333-3333", "Finans Müdürü", "Finans"),
                ("ik", "İnsan Kaynakları", "ik@ozemmedikal.com", "444-444-4444", "İK Uzmanı", "İnsan Kaynakları"),
                ("ihale", "İhale", "ihale@ozemmedikal.com", "555-555-5555", "İhale Yetkilisi", "İhale"),
                ("evrak", "Evrak", "info@ozemmedikal.com", "555-555-5555", "Evrak İşlemleri", "Evrak"),
                ("istatistik", "İstatistik", "istatistik@ozemmedikal.com", "555-555-5555", "İstatistik Yetkilisi", "İstatistik"),
                ("it", "Bilgi İşlem", "onur.kunac@ozemmedikal.com", "536-700-3551", "IT Uzmanı", "IT"),
                ("aplikasyon", "Aplikasyon", "aplikasyon@ozemmedikal.com", "555-000-0001", "Aplikasyon Uzmanı", "Aplikasyon"),
                ("lojistik", "Lojistik", "lojistik@ozemmedikal.com", "555-000-0002", "Lojistik Sorumlusu", "Lojistik"),
                ("istatistikgiris", "İstatistik Giriş", "istgiris@ozemmedikal.com", "555-000-0003", "İstatistik Giriş", "İstatistikGiris"),
                ("kotatakip", "Kota Takip Kullanıcısı", "kotatakip@ozemmedikal.com", "555-000-0005", "Kota Takip", "KotaTakip"),
                ("kota","Kota Takip Kullanıcısı","kota@ozemmedikal.com","555-555-5555","Kota Takip","KotaTakip"),
                ("ozemfatura","Birim Fiyat Kullanıcısı","ozemfatura@ozemmedikal.com","555-555-5555","Birim Fiyat","Birim")
            };

            foreach (var (UserName, FullName, Email, PhoneNumber, Title, Role) in users)
            {
                var user = new ApplicationUser
                {
                    UserName = UserName,
                    FullName = FullName,
                    Email = Email,
                    PhoneNumber = PhoneNumber,
                    Title = Title,
                    EmailConfirmed = true,
                    IsApproved = true
                };

                var result = await userManager.CreateAsync(user, ilkSifre);
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(user, Role);
            }
        }
    }
}
