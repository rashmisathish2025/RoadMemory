using System.Collections.Generic;
using UnityEngine;

namespace RoadMemory.Data
{
    public enum SignboardCategoryStyle
    {
        None,
        AcademicLandmark,
        MensHostel,
        WomensHostel,
        FoodOutlet,
        FacilityOrService
    }

    public struct VerifiedBuildingLabel
    {
        public string displayText;
        public SignboardCategoryStyle style;
    }

    /// <summary>
    /// Official VIT Vellore verified academic and hostel label mapping (matched by building_id).
    /// No guesswork: unverified buildings return SignboardCategoryStyle.None.
    /// </summary>
    public static class BuildingLabelCatalog
    {
        private static readonly Dictionary<string, VerifiedBuildingLabel> ExactLabels =
            new Dictionary<string, VerifiedBuildingLabel>
            {
                // --- PART 1: Verified Academic Buildings ---
                { "BLDG_14938176",   new VerifiedBuildingLabel { displayText = "<b><size=135%>MB</size></b>\nDr. M.G.R. Block", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_20994538",   new VerifiedBuildingLabel { displayText = "<b><size=135%>GDN</size></b>\nG.D. Naidu Block", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_370764917",  new VerifiedBuildingLabel { displayText = "<b><size=135%>CDMM</size></b>\nCDMM Building", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_20827200",   new VerifiedBuildingLabel { displayText = "<b><size=135%>SMV</size></b>\nSri M. Visvesvaraya Building", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_1095528321", new VerifiedBuildingLabel { displayText = "<b><size=135%>CBMR</size></b>\nCBMR Building", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_21134208",   new VerifiedBuildingLabel { displayText = "<b><size=135%>TT</size></b>\nTechnology Tower", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_20995799",   new VerifiedBuildingLabel { displayText = "<b><size=135%>SJT</size></b>\nSilver Jubilee Tower", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_741165347",  new VerifiedBuildingLabel { displayText = "<b><size=135%>GANDHI</size></b>\nGandhi Block", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_93127404",   new VerifiedBuildingLabel { displayText = "<b><size=135%>CTS</size></b>\nCTS Building", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_1542862452", new VerifiedBuildingLabel { displayText = "<b><size=135%>PRP</size></b>\nPearl Research Park", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_93175156",   new VerifiedBuildingLabel { displayText = "<b><size=135%>LIBRARY</size></b>\nE.V.R. Periyar Library", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_1543934178", new VerifiedBuildingLabel { displayText = "<b><size=125%>PRP-ANNEX</size></b>\nPearl Research Park Annex", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_412303843",  new VerifiedBuildingLabel { displayText = "<b><size=125%>SJT ANNEX</size></b>\nSilver Jubilee Tower Annex", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_1432256650", new VerifiedBuildingLabel { displayText = "<b><size=125%>TT ANNEXE</size></b>\nTechnology Tower Annexe", style = SignboardCategoryStyle.AcademicLandmark } },
                { "BLDG_1548342976", new VerifiedBuildingLabel { displayText = "<b><size=125%>ANNA AUDI</size></b>\nAnna Auditorium", style = SignboardCategoryStyle.AcademicLandmark } },

                // --- PART 2A: Verified MEN'S HOSTEL Blocks ---
                { "BLDG_21239227",   new VerifiedBuildingLabel { displayText = "<b><size=130%>A BLOCK - ALBERT EINSTEIN BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_1117413508", new VerifiedBuildingLabel { displayText = "<b><size=145%>B BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_741164860",  new VerifiedBuildingLabel { displayText = "<b><size=145%>B ANNEX</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21239226",   new VerifiedBuildingLabel { displayText = "<b><size=145%>C BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21358623",   new VerifiedBuildingLabel { displayText = "<b><size=130%>D BLOCK - NELSON MANDELA BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_556539018",  new VerifiedBuildingLabel { displayText = "<b><size=145%>D ANNEX</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21358622",   new VerifiedBuildingLabel { displayText = "<b><size=145%>E BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_556539007",  new VerifiedBuildingLabel { displayText = "<b><size=145%>F BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21358621",   new VerifiedBuildingLabel { displayText = "<b><size=145%>G BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_556538998",  new VerifiedBuildingLabel { displayText = "<b><size=130%>H BLOCK - JOHN F. KENNEDY BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_556538997",  new VerifiedBuildingLabel { displayText = "<b><size=130%>J BLOCK - JOHN F. KENNEDY BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21136438",   new VerifiedBuildingLabel { displayText = "<b><size=120%>K BLOCK - DR. SARVEPALLI RADHAKRISHNAN BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21136436",   new VerifiedBuildingLabel { displayText = "<b><size=120%>L BLOCK - NETAJI SUBHAS CHANDRA BOSE BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21136437",   new VerifiedBuildingLabel { displayText = "<b><size=145%>L ANNEXE</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21109571",   new VerifiedBuildingLabel { displayText = "<b><size=120%>M BLOCK - QUAID-E-MILLAT MUHAMMED ISMAIL BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_1540238549", new VerifiedBuildingLabel { displayText = "<b><size=120%>M ANNEX - QUAID-E-MILLAT MUHAMMED ISMAIL - M ANNEX</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21109570",   new VerifiedBuildingLabel { displayText = "<b><size=130%>N BLOCK - CHARLES DARWIN BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_1540524509", new VerifiedBuildingLabel { displayText = "<b><size=125%>N ANNEX - CHARLES DARWIN - N ANNEX</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_1539926098", new VerifiedBuildingLabel { displayText = "<b><size=130%>P BLOCK - SARDAR PATEL BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21111598",   new VerifiedBuildingLabel { displayText = "<b><size=130%>Q BLOCK - VAJPAYEE BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_21116787",   new VerifiedBuildingLabel { displayText = "<b><size=115%>R BLOCK - MUTHAMIZH ARIGNAR KALAIGNAR M. KARUNANIDHI BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_1432256652", new VerifiedBuildingLabel { displayText = "<b><size=130%>S BLOCK - ABDUL KALAM BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },
                { "BLDG_1432256651", new VerifiedBuildingLabel { displayText = "<b><size=125%>T BLOCK - JAGADISH CHANDRA BOSE BLOCK</size></b>\n<size=85%>MEN'S HOSTEL</size>", style = SignboardCategoryStyle.MensHostel } },

                // --- PART 2B: Verified LADIES HOSTEL Blocks ---
                { "BLDG_20992887",   new VerifiedBuildingLabel { displayText = "<b><size=145%>A BLOCK</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_370766286",  new VerifiedBuildingLabel { displayText = "<b><size=145%>B BLOCK</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_21161420",   new VerifiedBuildingLabel { displayText = "<b><size=135%>MOTHER TERESA BLOCK (C)</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_21161419",   new VerifiedBuildingLabel { displayText = "<b><size=135%>JHANSI RANI BLOCK (D)</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_21145439",   new VerifiedBuildingLabel { displayText = "<b><size=135%>IDA SCUDDER BLOCK (E)</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_21145438",   new VerifiedBuildingLabel { displayText = "<b><size=140%>LH E ANNEX</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_21145440",   new VerifiedBuildingLabel { displayText = "<b><size=135%>SUU KYI BLOCK (F)</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_1095528323", new VerifiedBuildingLabel { displayText = "<b><size=145%>G BLOCK</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_1095528324", new VerifiedBuildingLabel { displayText = "<b><size=145%>H BLOCK</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },
                { "BLDG_1557664366", new VerifiedBuildingLabel { displayText = "<b><size=145%>J BLOCK</size></b>\n<size=85%>LADIES HOSTEL</size>", style = SignboardCategoryStyle.WomensHostel } },

                // --- Food Outlets & Key Campus Facilities ---
                { "BLDG_93175238",   new VerifiedBuildingLabel { displayText = "<b>FOODYS</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_93175157",   new VerifiedBuildingLabel { displayText = "<b>GDN CANTEEN</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_1277831744", new VerifiedBuildingLabel { displayText = "<b>CHILLOUT PLAZA</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_556538992",  new VerifiedBuildingLabel { displayText = "<b>FOOD COURT</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_1550345554", new VerifiedBuildingLabel { displayText = "<b>ONE FOOD WORLD</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_556538990",  new VerifiedBuildingLabel { displayText = "<b>DC BAKERY</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_1543127073", new VerifiedBuildingLabel { displayText = "<b>QUICK BITES</b>", style = SignboardCategoryStyle.FoodOutlet } },
                { "BLDG_370765052",  new VerifiedBuildingLabel { displayText = "<b>HEALTH CENTRE</b>", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_1544710223", new VerifiedBuildingLabel { displayText = "<b>INDIAN BANK</b>", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_149736856",  new VerifiedBuildingLabel { displayText = "<b>BALAJI BOOK STORES</b>", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_1259736225", new VerifiedBuildingLabel { displayText = "<b>CHOTA DHOBI</b>\nLaundry Services", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_669208236",  new VerifiedBuildingLabel { displayText = "<b>MH INDOOR STADIUM</b>", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_265902945",  new VerifiedBuildingLabel { displayText = "<b>LH INDOOR SPORTS</b>", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_741164862",  new VerifiedBuildingLabel { displayText = "<b>OUTDOOR STADIUM</b>", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_1555145366", new VerifiedBuildingLabel { displayText = "<b>MAIN GATE</b>\nVIT Vellore Entrance", style = SignboardCategoryStyle.FacilityOrService } },
                { "BLDG_1530184785", new VerifiedBuildingLabel { displayText = "<b>GATE 3A</b>", style = SignboardCategoryStyle.FacilityOrService } },
            };

        public static bool TryGetVerifiedLabel(string buildingId, out VerifiedBuildingLabel label)
        {
            if (string.IsNullOrEmpty(buildingId))
            {
                label = default;
                return false;
            }
            return ExactLabels.TryGetValue(buildingId, out label);
        }
    }
}
