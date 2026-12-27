using System;
using System.Globalization;
using System.Security.Cryptography;

namespace AreArpg.Core
{
    // Baked from actual pilot city meshes. Grid cells include the player's body clearance.
    // The grid grants no story admission or unlock.
    public static class OpenWorldPilotBlackCityTechnicalLayout
    {
        public const string GeometrySha="bbb2e5babd16f68e73588d57d90b696c8358ddfbc09ebd7a870c1df0ed10f5d0";
        public const int MinX=1595500,MinZ=-261000,CellMm=500,Width=343,Height=325,GateX=1596000,EntryZ=-180000;
        private static readonly byte[] Cells=Load();
        private static byte[] Load()
        {
            var bytes=Convert.FromBase64String(Encoded);
            using(var sha=SHA256.Create())
            {
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=GeometrySha)
                    throw new InvalidOperationException("City grid hash mismatch");
            }
            if(bytes.Length!=28+(Width*Height+7)/8||bytes[0]!=79||bytes[1]!=87||bytes[2]!=67||bytes[3]!=71||
                Read(bytes,4)!=2||Read(bytes,8)!=Width||Read(bytes,12)!=Height||
                Read(bytes,16)!=MinX||Read(bytes,20)!=MinZ||Read(bytes,24)!=CellMm)throw new InvalidOperationException("City grid header mismatch");
            return bytes;
        }
        private static int Read(byte[] b,int i)=>b[i]|b[i+1]<<8|b[i+2]<<16|b[i+3]<<24;
        public static bool CanStand(long x,long z)
        {
            if(x<MinX||x>MinX+(Width-1)*CellMm||z<MinZ||z>MinZ+(Height-1)*CellMm)return false;
            int i=(int)((x-MinX+CellMm/2)/CellMm),j=(int)((z-MinZ+CellMm/2)/CellMm),n=j*Width+i;
            return (Cells[28+(n>>3)]&(1<<(n&7)))!=0;
        }
        private const string Encoded=
            "T1dDRwIAAABXAQAARQEAAGxYGAB4BPz/9AEAAAAAgP////////////////////////////////////////////////8PAAAAAMD/"+
            "////////////////////////////////////////////////BwAAAADg////////////////////////////////////////////"+
            "/////wMAAAAA8P////////////////////////////////////////////////8BAAAAAPj/////////////////////////////"+
            "////////////////////AAAAAAD8////////////////////////////////////////////////fwAAAAAA/v//////////////"+
            "/////////////////////////////////z8AAAAAAP////////////////////////////////////////////////8fAAAAAID/"+
            "////////////////////////////////////////////////DwAAAADA////////////////////////////////////////////"+
            "/////wcAAAAA4P////////////////////////////////////////////////8DAAAAAPD/////////////////////////////"+
            "////////////////////AQAAAAD4/////////////wAAgP////////8DAAD+/////////////////wAAAAAA/P///////////38A"+
            "AMD/////////AQAA/////////////////38AAAAAAP7///////////8/AADgAQDA/////wAAgAcAAP////////////8/AAAAAAD/"+
            "////////PwCAHwAA8AAA4P///38AAMADAIAfAAD/////////HwAAAACA/////////x8AwA8AAHgAAPD///8/AADgAQDADwCA////"+
            "/z8A4A8AAAAAwP//AwD4//8PAOAHAAA8AAD4////HwAA8AAA4AcAwP////8fAPAHAADg/////wEA/P//BwDwAwAAHgAA/P///w8A"+
            "AHgAAPADAOD/////DwD4//8P8P////8AAP7//wMA+AEAAA8AAP7///8HAAA8AAD4AQDw/////wcA/P//B/j///9/AAD///8BAPwA"+
            "AIAHAAD/////AwAAHgAA/AAA+P////8DAP7//wP8////PwCA////AAB+AADAAwCA/////wEAAA8AAH4AAPz/////AQD///8B/v//"+
            "/x8AwP//fwAAPwAA4AEAwP////8AAIAHAAA/AAD+/////wCA////AP////8PAOD//z8AgB8AAPAAAOD///9/AADAAwCAHwAA////"+
            "/38AwP//f4D/////BwDw//8fAMAPAAB4AADw////PwAA4AEAwA8AgP////8/AOD//z/A/////wMA+P//DwDgBwAAPAAA+P///x8A"+
            "APAAAOAHAMD/////HwDw//8f4P////8BAPz//wcA8AMAAB4AAPz///8PAAB4AADwAwDg/////w8A+P//D/D/////AAD+//8DAPgB"+
            "AAAPAAD+////BwAAPAAA+AEA8P////8HAPz//wf4////fwAA////AQD8AACABwAA/////wMAAB4AAPwAAPj/////AwD+//8D/P//"+
            "/z8AgP///wAAfgAAwAMAgP////8BAAAPAAB+AAD8/////wEA////Af7///8fAMD//38AAD8AAOABAMD/////AACABwAAPwAA/v//"+
            "//8AgP///wD/////DwDg//8/AIAfAADwAADg////fwAAwAMAgB8AAP////9/AMD//3+A////////////HwDADwAAeAAA8P///z8A"+
            "AOABAMAPAID/////PwDg//8/wP///////////w8A4AcAADwAAPj///8fAADwAADgBwDA////////////H+D///////////////8D"+
            "AAAeAAD8////DwAAeAAA8P///////////////w/w////////////////AQAA/////////wcAAPz///////////////////8H+P//"+
            "/////////////wAAgP////////8DAAD+////////////////////A/z/////////////////////////////////////////////"+
            "/////////wH+//////////////////////////////////////////////////////8A////////////////////////////////"+
            "//////////////////////9/gP//////////////////////////////////////////////////////P8D/////////////////"+
            "/////////////////////////////////////x/g//////////////////////////////////////////////////////8P8P//"+
            "////////////////////////////////////////////////////B/j/////////////////////////////////////////////"+
            "/////////wP8//////////////////////////////////////////////////////8B/v//////////////////////////////"+
            "////////////////////////AP//////////////////////////////////////////////////////f4D/////////////////"+
            "/////////////////////////////////////z/A//////////////////////////////////////////////////////8f4P//"+
            "////////////////////////////////////////////////////D/D/////////////////////////////////////////////"+
            "/////////wf4//////////////////////////////////////////////////////8D/P//////////////////////////////"+
            "////////////////////////Af7//////////////////////////////////////////////////////wD/////////////////"+
            "/////////////////////////////////////3+A//////////////////////////////////////////////////////8/wP//"+
            "////////////////////////////////////////////////////H+D/////////////////////////////////////////////"+
            "/////////w/w//////////////////////////////////////////////////////8H+P//////////////////////////////"+
            "////////////////////////A/z//////////////////////////////////////////////////////wH+////////////////"+
            "//////////////////////////////////////8A//////////////////////////////////////////////////////9/gP//"+
            "////////////////////////////////////////////////////P8D/////////////////////////////////////////////"+
            "/////////x/g//////////////////////////////////////////////////////8P8P//////////////////////////////"+
            "////////////////////////B/j//////////////////////////////////////////////////////wP8////////////////"+
            "//////////////////////////////////////8B/v//////////////////////////////////////////////////////AP//"+
            "////////////////////////////////////////////////////f4D/////////////////////////////////////////////"+
            "/////////z/A//////////////////////////////////////////////////////8f4P//////////////////////////////"+
            "////////////////////////D/D//////////////////////////////////////////////////////wf4////////////////"+
            "//////////////////////////////////////8D/P//////////////////////////////////////////////////////Af7/"+
            "/////////////////////////////////////////////////////wD/////////////////////////////////////////////"+
            "/////////3+A//////////////////////////////////////////////////////8/wP//////////////////////////////"+
            "////////////////////////H+D//////////////////////////////////////////////////////w/w////////////////"+
            "//////////////////////////////////////8H+P////////////////////////////////8PAAD4////////////////A/wH"+
            "AAAAAAD4////////////////////////BwAA/P///////x8AAPD//wH+AwAAAAAA/P8fAAD8/////////////////wMAAA4AAPj/"+
            "//8PAAD4//8A/wEAAAAAAP7/DwAA/v////////////8HAPwBAAAHAAD8////BwAAAABwgP8AAAAAAAD//wcAAH8AAP//////////"+
            "AwD+AACAAwAA/v///wMAAAAAOMB/AAAAAACA//8DAIA/AID/AAD+/////wEAfwAAwAEAAP////8BAAAAABzgPwAAAAAAwP//AQDA"+
            "HwDAfwAA//////8AgD8AAOAAAID/////AAAAAAAO8B8AAAAAAOD//wAA4A8A4D8AgP////9/AMAfAABwAADA////fwAAAAAAB/gP"+
            "AAAAAADw/38AAPAHAPAfAMD/////PwDgDwAAOAAA4P///z8AAAAAgAP8BwAAAAAA+P8/AAD4AwD4DwDg/////x8A8AcAABwAAPD/"+
            "//8fAAAAAMAB/gMAAAAAAPz/HwAA/AEA/AcA8P////8PAPgDAAAOAAD4////DwAAAADgAP8BAAAAAAD+/w8AAP4AAP4DAPj/////"+
            "BwD8AQAABwAA/P///wcAAAAAcID/AAAAAAAA//8HAAB/AAD/AQD8/////wMA/gAAgAMAAP7///8DAAAAADjAfwAAAAAAgP//AwCA"+
            "PwCA/wAA/v////8BAH8AAMABAAD/////AQAAAAAc4D8AAAAAAMD//wEAwB8AwH8AAP//////AIA/AADgAACA/////wAAAAAADvAf"+
            "AAAAAADg//8AAOAPAOA/AID/////fwDAHwAAcAAAwP///38AAAAAAAf4DwAAAAAA8P9/AADwBwDwHwDA/////z8A4A8AADgAAOD/"+
            "//8/AAAAAIAD/AcAAAAAAPj/PwAA+AMA+A8A4P////8fAPAHAAAcAADw////HwAAAADAAf4DAAAAAAD8/x8AAPwBAPwHAPD/////"+
            "DwD4AwAADgAA+P///w8AAAAA4AD/AQAAAAAA/v8PAAD+AAD+AwD4/////wcA/AEAAAcAAPz///8HAAAAAHCA/wAAAAAAAP//BwAA"+
            "fwAA//////////8DAP4AAIADAAD+////AwAAAAA4wH8AAAAAAID//wMAgP//////////////AQB/AADAAQAA/////wEAAAAAHOA/"+
            "AAAAAADA//8BAMD/////////////////PwAA4AAAgP////8AAID//w/wHwAAAAAA4P///////////////////////x8AAPD/////"+
            "//9/AADA//8H+P////////////////////////////////8PAAD4////////////////A/z/////////////////////////////"+
            "/////////////////////////wH+//////////////////////////////////////////////////////8A////////////////"+
            "//////////////////////////////////////9/gP//////////////////////////////////////////////////////P8D/"+
            "/////////////////////////////////////////////////////x/g////////////////////////////////////////////"+
            "//////////8P8P//////////////////////////////////////////////////////B/j/////////////////////////////"+
            "/////////////////////////wP8//////////////////////////////////////////////////////8B/v//////////////"+
            "////////////////////////////////////////AP//////////////////////////////////////////////////////f4D/"+
            "/////////////////////////////////////////////////////z/A////////////////////////////////////////////"+
            "//////////8f4P//////////////////////////////////////////////////////D/D/////////////////////////////"+
            "/////////////////////////wf4//////////////////////////////////////////////////8DAAAC/P//////////DwAA"+
            "YAAAwAAAAP7/////////////////////////AQAAAf7//////////wcAADAAAGAAAAD/////AQDA/////////////////wAAgAD/"+
            "fwAA/P////8DAAAYAAAwAACA/////wAA4P///////////////38AAECA/z8AAP7/////AQAADAAAGAAAwP///38AAPAHAPD/////"+
            "////PwAgAAAgwP8fAAABAPD//wAAAAYAAAwAAOD///8/AAD4AwD4DwDg/////x8AEAAAEOD/DwCAAAD4/38AAAADAAAGAADw////"+
            "HwAA/AEA/AcA8P////8PAAgAAAjw/wcAQAAA/P8/AACAAQAAAwAA+P///w8AAP4AAP4DAPj/////BwAEAAAE+P8DACAAAP7/HwAA"+
            "wAAAgAEAAPz///8HAAB/AAD/AQD8/////wMAAgAAAvz/AQAQAAD//w8AAGAAAMAAAAD+////AwCAPwCA/wAA/v////8BAAEAAAH+"+
            "/wAACACA//8HAAAwAABgAAAA/////wEAwB8AwH8AAP//////AIAAAIAA/38AAAQAwP//AwAAGAAAMAAAgP////8AAOAPAOA/AID/"+
            "////fwBAAABAgP8/AAACAOD//wEAAAwAABgAAMD///9/AADwBwDwHwDA/////z8AIAAAIMD/HwAAAQDw//8AAAAGAAAMAADg////"+
            "PwAA+AMA+A8A4P////8fABAAABDg/w8AgAAA+P9/AAAAAwAABgAA8P///x8AAPwBAPwHAPD/////DwAIAAAI8P8HAEAAAPz/PwAA"+
            "gAEAAAMAAPj///8PAAD+AAD+AwD4/////wcABAAABPj/AwAgAAD+/x8AAMAAAIABAAD8////BwAAfwAA/wEA/P////8DAAIAAAL4"+
            "/wEAEAAA//8PAABgAADAAAAA/v///wMAgD8AgP8AAP7/////AQABAAAB+P8AAAgAgP//BwAAMAAAYAAAAP////8BAMAfAMB/AAD/"+
            "/////wCAAACAAPx/AAAEAMD//wMAABgAADAAAID/////AADgDwDgPwCA/////38AQAAAQAD+PwAA/v////8BAAAMAAAYAADA////"+
            "fwAA8AcA8P////////8/ACAAACAA/x8AAP//////AAAABgAADAAA4P///z8AAPj///////////////8fAAAQgP8PAID/////fwAA"+
            "AAMAAAYAAPD///8fAAD8////////////////DwAACMD/BwDA/////z8AAIABAAADAAD4/////////////////////////wcAAATg"+
            "/wMA4P////////////////////////////////////////////8DAAAC8P8BAPD///9/+P//////////////h///////////////"+
            "/3/4////////Afz///j/////P/z//////////////8P///////////////8//P///////wD//3/8/////x/+///////////////h"+
            "////////////////H/7//////3+A//8//v////8P////////////////8P///////////////w////////8/wP//////////////"+
            "////////////////////////////////////////H+D//////////////////////////////////////////////////////+//"+
            "///////////////////////////////////////////////////////3////////////////////////////////////////////"+
            "////////////+/////////////////////////////////////////////////////////3/////////////////////////////"+
            "///////////////////////////+//////////////////////////////////////////////////////9/////////////////"+
            "////////////////////////////////////////v////////////////////////////////////////////////////////9//"+
            "///////////////////////////////////////////////////////v////////////////////////////////////////////"+
            "////////////9/////////////////////////////////////////////////////////v/////////////////////////////"+
            "///////////////////////////9/////////////////////////////////////////////////////////v//////////////"+
            "////////////////////////////////////////f////////////////////////////////////////////////////////7//"+
            "//////////////////////////////////////////////////////8f4P//////////////////////////////////////////"+
            "////////////D/D//////////////////////////////////////////////////////wf4///////////w//////////////8P"+
            "//////////////////D///////8D/P////////9/+P//////////////h////////////////3/4////////Afz/////////P/z/"+
            "/////////////8P///////////////8//P///////wD8/////////x/+///////////////h////////////////H/7//////38A"+
            "/v////////////////////////////////////////////////////8/AH8AAMD///////////////////////8PAABgAADAAQAA"+
            "////////////H4A/AADg////////////////////////BwAAMAAA4AAAgP///////////w/AHwAAcAAA/P//////////////////"+
            "/wMAABgAAHAAAMD/////AQBwAMAH4A8AADgAAP7//wEA/A8A+A8AgP////8BAAAMAAA4AADg/////wAAOADgA/AHAAAcAAD///8A"+
            "AP4HAPwHAMD/////AAAABgAAHAAA8P///38AABwA8AH4AwAADgCA//9/AAD/AwD+AwDg////fwAAAAMAAA4AAPj///8/AAAOAPgA"+
            "/gEAAAcAwP//PwCA/wEA/wEA8P///z8AAIABAAAHAAD8////HwAABwB8gP8AAIADAOD//x8AwP8AgP8AAPj///8fAADAAACAAwAA"+
            "/v///w8AgAMAPsB/AADAAQDw//8PAOB/AMB/AAD8////DwAAYAAAwAEAAP////8HAMABAB/gPwAA4AAA+P//BwDwPwDgPwAA/v//"+
            "/wcAADAAAOAAAID/////AwDgAIAP8B8AAHAAAPz//wMA+B8A8B8AAP////8DAAAYAABwAADA/////wEAcADAB/gPAAA4AAD+//8B"+
            "APwPAPgPAID/////AQAADAAAOAAA4P////8AADgA4AP8BwAAHAAA////AAD+BwD8BwDA/////wAAAAYAABwAAPD///9/AAAcAPAB"+
            "/gMAAA4AgP//fwAA/wMA/gMA4P///38AAAADAAAOAAD4////PwAADgD4AP8BAAAHAMD//z8AgP8BAP8BAPD///8/AACAAQAABwAA"+
            "/P///x8AAAcAfID/AACAAwDg//8fAMD/AID/AAD4////HwAAwAAAgAMAAP7///8PAIADAD7AfwAAwAEA8P//DwDgfwDAfwAA/P//"+
            "/w8AAGAAAMABAAD/////BwDAAQAf4D8AAOAAAPj//wcA8D8A4D8AAP7///8HAAAwAADgAACA/////wMA4ACAD/AfAABwAAD8//8D"+
            "APgfAPAfAAD/////AwAAGAAAcAAAwP////8BAHAAwAf4DwAAOAAA/v//AQD8DwD4DwCA/////wEAAAwAADgAAOD/////AAA4AOAD"+
            "/AcAABwAAP////////////////////8AAAAGAAAcAADw////fwAAHADwAf4DAAD+//////////////////////9/AAAAAwAADgAA"+
            "+P///////////wD/AQAA////////////////////////PwAAgAEAAAcAAPz//////////3+A////////////////////////////"+
            "//////////////////////////8/wP//////////////////////////////////////////////////////H+D/////////////"+
            "/////////////////////////////////////////w/w//////////////////////////////////////////////////////8H"+
            "+P//////////////////////////////////////////////////////A/z/////////////////////////////////////////"+
            "/////////////wH+//////////////////////////////////////////////////////8A////////////////////////////"+
            "//////////////////////////9/gP//////////////////////////////////////////////////////P8D/////////////"+
            "/////////////////////////////////////////x/g//////////////////////////////////////////////////////8P"+
            "8P//////////////////////////////////////////////////////B/j/////////////////////////////////////////"+
            "/////////////wP8//////////////////////////////////////////////////////8B/v//////////////////////////"+
            "////////////////////////////AP//////////////////////////////////////////////////////f4D/////AACA////"+
            "//8HAADw/////////////////////////////////z/A////fwAAwP//AQAAAwAA+P//////////////////////////AAAA/v8f"+
            "4P///z8AAOD//wAAgAEAAPz/////////////////////////fwAAAP//D/D/AQAfAADw/38AAMAAAAAeAAD/////////////////"+
            "/////z8AAID//wf4/wCADwAA+P8/AABgAAAADwCA/////x8AwP8AgP8AAPj///8fAAAAAMAD/H8AwAcAAPz/HwAAMAAAgAcAwP//"+
            "//8PAOB/AMB/AAD8////DwAAAADgAf4/AOADAAD+/w8AABgAAMADAOD/////BwDwPwDgPwAA/v///wcAAAAA8AD/HwDwAQAA//8H"+
            "AAAMAADgAQDw/////wMA+B8A8B8AAP////8DAAAAAHiA/w8A+AAAgP//AwAABgAA8AAA+P////8BAPwPAPgPAID/////AQAAAAA8"+
            "wP8HAHwAAMD//wEAAAMAAHgAAPz/////AAD+BwD8BwDA/////wAAAAAAHuD/AwA+AADg//8AAIABAAA8AAD+////fwAA/wMA/gMA"+
            "4P///38AAAAAAA/w/wEAHwAA8P9/AADAAAAAHgAA/////z8AgP8BAP8BAPD///8/AAAAAIAH+P8AgA8AAPj/PwAAYAAAAA8AgP//"+
            "//8fAMD/AID/AAD4////HwAAAADAA/x/AMAHAAD8/x8AADAAAIAHAMD/////DwDgfwDAfwAA/P///w8AAAAA4AH+PwDgAwAA/v8P"+
            "AAAYAADAAwDg/////wcA8D8A4D8AAP7///8HAAAAAPAA/x8A8AEAAP//BwAADAAA4AEA8P////8DAPgfAPAfAAD/////AwAAAAB4"+
            "gP8PAPgAAID//wMAAAYAAPAAAPj/////AQD8DwD4DwCA/////wEAAAAAPMD/BwB8AADA//8BAAADAAB4AAD8/////wAA/gcA/AcA"+
            "wP////8AAAAAAB7g/wMAPgAA4P//AACAAQAAPAAA/v///38AAP8DAP4DAOD///9/AAAAAAAP8P8BAB8AAPD/fwAAwAAAAB4AAP//"+
            "//8/AID/AQD/AQDw////PwAAAACAB/j/AIAPAAD4/z8AAGAAAAAPAID/////HwDA/wCA/wAA+P///x8AAAAAwAP8fwDABwAA/P8f"+
            "AAAwAACABwDA//////////////////////8PAADg//8B/v///wMAAP7/DwAAGAAAwP//////////////////////////BwAA8P//"+
            "AP////8BAAD//wcAAAwAAOD//////////////////////////wMAAPj/f4D/////AACA//////8HAADw////////////////////"+
            "/////////////z/A//////////////////////////////////////////////////////8f4P//////////////////////////"+
            "////////////////////////////D/D//////////////////////////////////////////////////////wf4////////////"+
            "//////////////////////////////////////////8D/P//////////////////////////////////////////////////////"+
            "Af7//////////////////////////////////////////////////////wD/////////////////////////////////////////"+
            "/////////////3+A//////////////////////////////////////////////////////8/wP//////////////////////////"+
            "////////////////////////////H+D//////////////////////////////////////////////////////w/w////////////"+
            "//////////////////////////////////////////8H+P//////////////////////////////////////////////////////"+
            "A/z//////////////////////////////////////////////////////wH+////////////////////////////////////////"+
            "//////////////8A//////////////////////////////////////////////////////9/gP//////////////////////////"+
            "////////////////////////////P8D//////////////////////////////////////////////////////x/g////////////"+
            "//////////////////////////////////////////8P8P//////////////////////////////////////////////////////"+
            "B/j//////////////////////////////////////////////////////wP8////////////////////////////////////////"+
            "//////////////8B/v//////////////////////////////////////////////////////AP//////////////////////////"+
            "////////////////////////////f4D//////////////////////////////////////////////////////z/A////////////"+
            "//////////////////////////////////////////8f4P//////////////////////////////////////////////////////"+
            "D/D//////////////////////////////////////////////////////wf4////////////////////////////////////////"+
            "//////////////8D/P///////////////////////////wMAAAAAAAAAAAAA4P//////////Af7/////////////////////////"+
            "//8BAAAAAAAAAAAAAPD//////////wD/////////////////////////////AAAAAAAAAAAAAAD4/////////3+A////////////"+
            "////////////////fwAAAAAAAAAAAAAA/P////////8/wP///////////////////////////z8AAAAAAAAAAAAAAP7/////////"+
            "H+D///////////////////////////8fAAAAAAAAAAAAAAD//////////w/w////////////////////////////DwAAAAAAAAAA"+
            "AACA//////////8H+P///////////////////////////wcAAAAAAAAAAAAAwP//////////A/z/////////////////////////"+
            "//8DAAAAAAAAAAAAAOD//////////wH+////////////////////////////AQAAAAAAAAAAAADw//////////8A////////////"+
            "/////////////////wAAAAAAAAAAAAAA+P////////9/gP///////////////////////////38AAAAAAAAAAAAAAPz/////////"+
            "P8D///////////////////////////8/AAAAAAAAAAAAAAD+/////////x/g////////////////////////////HwAAAAAAAAAA"+
            "AAAA//////////8P8P///////////////////////////w8AAAAAAAAAAAAAgP//////////B/j/////////////////////////"+
            "//8HAAAAAAAAAAAAAMD//////////wP8////////////////////////////AwAAAAAAAAAAAADg//////////8B/v//////////"+
            "/////////////////wEAAAAAAAAAAAAA8P//////////AP////////////////////////////8AAAAAAAAAAAAAAPj/////////"+
            "f4D///////////////////8/AADg//9/AAAAAAAAAAAAAAD8/////////z/A////////////////////HwAA8P//PwAAAAAAAAAA"+
            "AAAA/v////////8f4P///////////////////w8AAPj//x8AAAAAAAAAAAAAAP//////////D/D///////////////8fAPAHAAD8"+
            "//8PAAAAAAAAAAAAAID///8BAPD//wf4////fwAA////////DwD4AwAA/v//BwAAAAAAAAAAAADA////AAD4//8D/P///z8AgP//"+
            "/wAA/gcA/AEAAP///wMAAAAAAAAAAAAA4P//fwAA/P//Af7///8fAMD//38AAP8DAP4AAID///8BAAAAAAAAAAAAAPD//z8AAP7/"+
            "/wD/////DwDg//8/AID/AQB/AADA////AAAAAAAAAAAAAAD4//8fAAD//3+A/////wcA8P//HwDA/wCAPwAA4P//fwAAAAAAAAAA"+
            "AAAA/P//DwCA//8/wP////8DAPj//w8A4H8AwB8AAPD//z8AAAAAAAAAAAAAAP7//wcAwP//H+D/////AQD8//8HAPA/AOAPAAD4"+
            "//8fAAAAAAAAAAAAAAD///8DAOD//w/w/////wAA/v//AwD4HwDwBwAA/P//DwAAAAAAAAAAAACA////AQDw//8H+P///38AAP//"+
            "/wEA/A8A+AMAAP7//wcAAAAAAAAAAAAAwP///wAA+P//A/z///8/AID///8AAP4HAPwBAAD///8DAAAAAAAAAAAAAOD//38AAPz/"+
            "/wH+////HwDA//9/AAD/AwD+AACA////AQAAAAAAAAAAAADw//8/AAD+//8A/////w8A4P//PwCA/wEAfwAAwP///wAAAAAAAAAA"+
            "AAAA+P//HwAA//9/gP////8HAPD//x8AwP8AgD8AAOD//38AAAAAAAAAAAAAAPz//w8AgP//P8D/////AwD4//8PAOB/AMAfAADw"+
            "//8/AAAAAAAAAAAAAAD+//8HAMD//x/g/////wEA/P//BwDwPwDgDwAA+P//HwAAAAAAAAAAAAAA////AwDg//8PAADw//8AAP7/"+
            "/wMA+B8A8AcAAPz//w8AAAAAAAAAAAAAgP///wEA8AEAAAAA+P9/AAD///////8PAPgDAAD+//8HAAAAAAAAAAAAAMD///8AAPgA"+
            "AAAAAPz/////////////BwD8AQAA////AwAAAAAAAAAAAADg//9/AAB8AAAAAAD+/////////////////wAAgP///wEAAAAAAAAA"+
            "AAAA8P//////PwAAAAAA/////////////////38AAMD///8AAAAAAAAAAAAAAPj//////x8AAAAAgP////////////////8/AADg"+
            "//9/AAAAAAAAAAAAAAD8//////8PAAAAAMD/////////////////////////PwAAAAAAAAAAAAAA/v//////BwAAAADg////////"+
            "/////////////////x8AAAAAAAAAAAAAAP///////wMAAAAA8P////////////////////////8PAAAAAAAAAAAAAID///////8B"+
            "AAAAAPj/////////////////////////BwAAAAAAAAAAAADA////////AAAAAAD8/////////////////////////wMAAAAAAAAA"+
            "AAAA4P//////fwAAAAAA/v////////////////////////8BAAAAAAAAAAAAAPD//////z8AAAAAAP//////////////////////"+
            "////AAAAAAAAAAAAAAD4//////8fAAAAAID/////////////////////////fwAAAAAAAAAAAAAA/P//////DwAAAADA////////"+
            "/////////////////z8AAAAAAAAAAAAAAP7//////wcAAAAA4P////////////////////////8fAAAAAAAAAAAAAAD///////8D"+
            "AAAAAPD/////////////////////////DwAAAAAAAAAAAACA////////AQAAAAD4////////////////////////////////////"+
            "/////////////wAAAA==";
    }

    public readonly struct OpenWorldPilotBlackCityTechnicalVisit
    {
        public const string Id="openworld-black-city-technical.v1";
        public readonly long Xmm,Zmm;
        internal OpenWorldPilotBlackCityTechnicalVisit(long x,long z){Xmm=x;Zmm=z;}
        public bool AtSeam=>Xmm==OpenWorldPilotBlackCityTechnicalLayout.MinX&&Zmm==OpenWorldPilotBlackCityTechnicalLayout.EntryZ;
        internal string Token()=>Id+"|"+OpenWorldPilotBlackCityTechnicalLayout.GeometrySha+"|"+Xmm.ToString(CultureInfo.InvariantCulture)+"|"+Zmm.ToString(CultureInfo.InvariantCulture);
        internal static bool TryRead(string raw,out OpenWorldPilotBlackCityTechnicalVisit v)
        {
            v=default;if(string.IsNullOrEmpty(raw)||raw.Length>160)return false;
            var f=raw.Split('|');var c=CultureInfo.InvariantCulture;
            if(f.Length!=4||f[0]!=Id||f[1]!=OpenWorldPilotBlackCityTechnicalLayout.GeometrySha||
                !long.TryParse(f[2],NumberStyles.None,c,out long x)||!long.TryParse(f[3],NumberStyles.AllowLeadingSign,c,out long z)||
                !OpenWorldPilotBlackCityTechnicalLayout.CanStand(x,z))return false;
            v=new OpenWorldPilotBlackCityTechnicalVisit(x,z);return v.Token()==raw;
        }
    }

    public sealed partial class CharacterProgression
    {
        public OpenWorldPilotBlackCityTechnicalVisit? PilotBlackCityTechnicalVisit{get;private set;}
        internal void SetPilotBlackCityTechnicalVisit(OpenWorldPilotBlackCityTechnicalVisit? v)
        {PilotBlackCityTechnicalVisit=v;if(v.HasValue)SetSection(OpenWorldPilotBlackCityTechnicalVisit.Id,v.Value.Token());else _sections.Remove(OpenWorldPilotBlackCityTechnicalVisit.Id);}
        private bool RestorePilotBlackCityTechnicalVisit()
        {
            PilotBlackCityTechnicalVisit=null;
            if(!_sections.TryGetValue(OpenWorldPilotBlackCityTechnicalVisit.Id,out var raw))return true;
            if(PilotUpperCliffVisit?.AtCityThreshold!=true||PilotUpperCliffVisit.Value.OffsetMm!=0||
                !OpenWorldPilotBlackCityTechnicalVisit.TryRead(raw,out var v))return false;
            PilotBlackCityTechnicalVisit=v;return true;
        }
    }
    public sealed partial class ArenaSimulation
    {
        // The historical visit token still describes geometry only. Admission is checked at the gate plane.
        internal bool TryBeginPilotBlackCityTechnicalVisit()
        {
            if(!CliffAnchor()||Progression.PilotUpperCliffVisit?.AtCityThreshold!=true||
                Progression.PilotUpperCliffVisit.Value.OffsetMm!=0||Progression.PilotBlackCityTechnicalVisit.HasValue)return false;
            ActiveResourceLand.RecordSkyAtCheckpoint();
            Progression.SetPilotBlackCityTechnicalVisit(new OpenWorldPilotBlackCityTechnicalVisit(OpenWorldPilotBlackCityTechnicalLayout.MinX,OpenWorldPilotBlackCityTechnicalLayout.EntryZ));return true;
        }
        internal bool TryEndPilotBlackCityTechnicalVisit()
        {
            if(!CliffAnchor()||Progression.PilotBlackCityTechnicalVisit?.AtSeam!=true)return false;
            ActiveResourceLand.RecordSkyAtCheckpoint();Progression.SetPilotBlackCityTechnicalVisit(null);return true;
        }
        private void StepPilotBlackCityTechnicalVisit(long xbp,long zbp)
        {
            if(!CliffAnchor()||Progression.PilotUpperCliffVisit?.AtCityThreshold!=true||!Progression.PilotBlackCityTechnicalVisit.HasValue)return;
            var v=Progression.PilotBlackCityTechnicalVisit.Value;
            ActiveResourceLand.AdvanceSkyTick();ActiveResourceLand.RecordSkyAtCheckpoint();
            if (v.AtSeam && xbp < 0)
            {
                TryEndPilotBlackCityTechnicalVisit();
                return;
            }
            bool inward = SlateEntryOpen;
            long speed=PlayerSpeedMmPerTick*FixedMath.Clamp(Progression.MoveSpeedBp,0,10000)/10000;
            long dx=speed*xbp/10000,dz=speed*zbp/10000;
            // A held stick can reach the western lip several metres off centre.
            // Spend the next westward steps walking back down the gate lane, not
            // snapping to the cliff or requiring a perfectly horizontal thumb.
            if (v.Xmm == OpenWorldPilotBlackCityTechnicalLayout.MinX && -dx > Math.Abs(dz))
            {
                dz = FixedMath.Clamp(OpenWorldPilotBlackCityTechnicalLayout.EntryZ - v.Zmm, dx, -dx);
                dx = 0;
            }
            long x=v.Xmm,z=v.Zmm,px=0,pz=0;
            int n=(int)Math.Max(1,(Math.Max(Math.Abs(dx),Math.Abs(dz))+199)/200);
            for(int i=1;i<=n;i++)
            {
                long sx=dx*i/n,sz=dz*i/n;
                long qx=Math.Max(OpenWorldPilotBlackCityTechnicalLayout.MinX,x+sx-px),qz=z+sz-pz;
                // The same plane is checked on EVERY inward crossing; no restriction outward.
                if(x<OpenWorldPilotBlackCityTechnicalLayout.GateX&&qx>=OpenWorldPilotBlackCityTechnicalLayout.GateX&&!inward)
                    qx=OpenWorldPilotBlackCityTechnicalLayout.GateX-1;
                // Stop at the guard until the player explains the delivery. Old technical
                // checkpoints on the far side still have a free westbound route out.
                if (Progression.SlateTrail < SlateStage.Guard && qx > SlateGuardX && qx > x)
                    qx = Math.Max(x, SlateGuardX);
                // Sequential axis traversal, each substep <= 200 mm, blocks diagonal corner cutting.
                if(OpenWorldPilotBlackCityTechnicalLayout.CanStand(qx,z))x=qx;
                if(OpenWorldPilotBlackCityTechnicalLayout.CanStand(x,qz))z=qz;
                px=sx;pz=sz;
            }
            // Final exact seam alignment is bounded by the remaining move along the actual gate lane.
            if(x==OpenWorldPilotBlackCityTechnicalLayout.MinX&&dx<0&&dz==0&&Math.Abs(z-OpenWorldPilotBlackCityTechnicalLayout.EntryZ)<=Math.Min(250,-dx-(v.Xmm-x)))
                z=OpenWorldPilotBlackCityTechnicalLayout.EntryZ;
            if(x!=v.Xmm||z!=v.Zmm)Progression.SetPilotBlackCityTechnicalVisit(new OpenWorldPilotBlackCityTechnicalVisit(x,z));
        }
    }
}
