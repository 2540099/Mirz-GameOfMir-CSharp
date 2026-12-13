using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DBServer.Common
{
    // ======================================================================
    // Grobal2.pas — 1:1 移植（对齐 M2 项目已跑通的结构体）
    // 非 EI 版（传奇2），工程未定义 MIR2EI
    // ======================================================================

    public static class Grobal2
    {
        // ================================================================
        // 协议常量 —— 逐值抄自台湾 Source\Common\Grobal2.pas（cp949）
        // 禁止按序号编号：五套编号空间相互重叠（SM_ 520~528 / DB_ 100~123 /
        // DBR_ 1100~1201 / ISM_ 100~113 / CM_ 100~1057 / MSM_ 1~123 / MCM_ 10~1003）
        // ================================================================

        // ---- 客户端消息（Mir200 -> Client 方向，DB 服务器转发用） (220) ----
        public const int SM_TEST                        = 1;
        public const int SM_STOPACTIONS                 = 2;
        public const int SM_ACTION_MIN                  = 5;
        public const int SM_THROW                       = 5;
        public const int SM_RUSH                        = 6;
        public const int SM_RUSHKUNG                    = 7;
        public const int SM_FIREHIT                     = 8;
        public const int SM_BACKSTEP                    = 9;
        public const int SM_TURN                        = 10;
        public const int SM_WALK                        = 11;
        public const int SM_SITDOWN                     = 12;
        public const int SM_RUN                         = 13;
        public const int SM_HIT                         = 14;
        public const int SM_HEAVYHIT                    = 15;
        public const int SM_BIGHIT                      = 16;
        public const int SM_SPELL                       = 17;
        public const int SM_POWERHIT                    = 18;
        public const int SM_LONGHIT                     = 19;
        public const int SM_DIGUP                       = 20;
        public const int SM_DIGDOWN                     = 21;
        public const int SM_FLYAXE                      = 22;
        public const int SM_LIGHTING                    = 23;
        public const int SM_WIDEHIT                     = 24;
        public const int SM_ACTION_MAX                  = 25;
        public const int SM_CROSSHIT                    = 35;
        public const int SM_ACTION2_MIN                 = 1000;
        public const int SM_ACTION2_MAX                 = 1099;
        public const int SM_DIE                         = 26;
        public const int SM_ALIVE                       = 27;
        public const int SM_MOVEFAIL                    = 28;
        public const int SM_HIDE                        = 29;
        public const int SM_DISAPPEAR                   = 30;
        public const int SM_STRUCK                      = 31;
        public const int SM_DEATH                       = 32;
        public const int SM_SKELETON                    = 33;
        public const int SM_NOWDEATH                    = 34;
        public const int SM_HEAR                        = 40;
        public const int SM_FEATURECHANGED              = 41;
        public const int SM_USERNAME                    = 42;
        public const int SM_WINEXP                      = 44;
        public const int SM_LEVELUP                     = 45;
        public const int SM_DAYCHANGING                 = 46;
        public const int SM_LOGON                       = 50;
        public const int SM_NEWMAP                      = 51;
        public const int SM_ABILITY                     = 52;
        public const int SM_HEALTHSPELLCHANGED          = 53;
        public const int SM_MAPDESCRIPTION              = 54;
        public const int SM_SYSMESSAGE                  = 100;
        public const int SM_GROUPMESSAGE                = 101;
        public const int SM_CRY                         = 102;
        public const int SM_WHISPER                     = 103;
        public const int SM_GUILDMESSAGE                = 104;
        public const int SM_ADDITEM                     = 200;
        public const int SM_BAGITEMS                    = 201;
        public const int SM_DELITEM                     = 202;
        public const int SM_UPDATEITEM                  = 203;
        public const int SM_ADDMAGIC                    = 210;
        public const int SM_SENDMYMAGIC                 = 211;
        public const int SM_DELMAGIC                    = 212;
        public const int SM_VERSION_AVAILABLE           = 500;
        public const int SM_VERSION_FAIL                = 501;
        public const int SM_PASSWD_SUCCESS              = 502;
        public const int SM_PASSWD_FAIL                 = 503;
        public const int SM_NEWID_SUCCESS               = 504;
        public const int SM_NEWID_FAIL                  = 505;
        public const int SM_CHGPASSWD_SUCCESS           = 506;
        public const int SM_CHGPASSWD_FAIL              = 507;
        public const int SM_QUERYCHR                    = 520;
        public const int SM_NEWCHR_SUCCESS              = 521;
        public const int SM_NEWCHR_FAIL                 = 522;
        public const int SM_DELCHR_SUCCESS              = 523;
        public const int SM_DELCHR_FAIL                 = 524;
        public const int SM_STARTPLAY                   = 525;
        public const int SM_STARTFAIL                   = 526;
        public const int SM_QUERYCHR_FAIL               = 527;
        public const int SM_OUTOFCONNECTION             = 528;
        public const int SM_PASSOK_SELECTSERVER         = 529;
        public const int SM_SELECTSERVER_OK             = 530;
        public const int SM_NEEDUPDATE_ACCOUNT          = 531;
        public const int SM_UPDATEID_SUCCESS            = 532;
        public const int SM_UPDATEID_FAIL               = 533;
        public const int SM_PASSOK_WRONGSSN             = 534;
        public const int SM_NOT_IN_SERVICE              = 535;
        public const int SM_DROPITEM_SUCCESS            = 600;
        public const int SM_DROPITEM_FAIL               = 601;
        public const int SM_ITEMSHOW                    = 610;
        public const int SM_ITEMHIDE                    = 611;
        public const int SM_OPENDOOR_OK                 = 612;
        public const int SM_OPENDOOR_LOCK               = 613;
        public const int SM_CLOSEDOOR                   = 614;
        public const int SM_TAKEON_OK                   = 615;
        public const int SM_TAKEON_FAIL                 = 616;
        public const int SM_EXCHGTAKEON_OK              = 617;
        public const int SM_EXCHGTAKEON_FAIL            = 618;
        public const int SM_TAKEOFF_OK                  = 619;
        public const int SM_TAKEOFF_FAIL                = 620;
        public const int SM_SENDUSEITEMS                = 621;
        public const int SM_WEIGHTCHANGED               = 622;
        public const int SM_CLEAROBJECTS                = 633;
        public const int SM_CHANGEMAP                   = 634;
        public const int SM_EAT_OK                      = 635;
        public const int SM_EAT_FAIL                    = 636;
        public const int SM_BUTCH                       = 637;
        public const int SM_MAGICFIRE                   = 638;
        public const int SM_MAGICFIRE_FAIL              = 639;
        public const int SM_MAGIC_LVEXP                 = 640;
        public const int SM_SOUND                       = 641;
        public const int SM_DURACHANGE                  = 642;
        public const int SM_MERCHANTSAY                 = 643;
        public const int SM_MERCHANTDLGCLOSE            = 644;
        public const int SM_SENDGOODSLIST               = 645;
        public const int SM_SENDUSERSELL                = 646;
        public const int SM_SENDBUYPRICE                = 647;
        public const int SM_USERSELLITEM_OK             = 648;
        public const int SM_USERSELLITEM_FAIL           = 649;
        public const int SM_BUYITEM_SUCCESS             = 650;
        public const int SM_BUYITEM_FAIL                = 651;
        public const int SM_SENDDETAILGOODSLIST         = 652;
        public const int SM_GOLDCHANGED                 = 653;
        public const int SM_CHANGELIGHT                 = 654;
        public const int SM_LAMPCHANGEDURA              = 655;
        public const int SM_CHANGENAMECOLOR             = 656;
        public const int SM_CHARSTATUSCHANGED           = 657;
        public const int SM_SENDNOTICE                  = 658;
        public const int SM_GROUPMODECHANGED            = 659;
        public const int SM_CREATEGROUP_OK              = 660;
        public const int SM_CREATEGROUP_FAIL            = 661;
        public const int SM_GROUPADDMEM_OK              = 662;
        public const int SM_GROUPDELMEM_OK              = 663;
        public const int SM_GROUPADDMEM_FAIL            = 664;
        public const int SM_GROUPDELMEM_FAIL            = 665;
        public const int SM_GROUPCANCEL                 = 666;
        public const int SM_GROUPMEMBERS                = 667;
        public const int SM_SENDUSERREPAIR              = 668;
        public const int SM_USERREPAIRITEM_OK           = 669;
        public const int SM_USERREPAIRITEM_FAIL         = 670;
        public const int SM_SENDREPAIRCOST              = 671;
        public const int SM_DEALMENU                    = 673;
        public const int SM_DEALTRY_FAIL                = 674;
        public const int SM_DEALADDITEM_OK              = 675;
        public const int SM_DEALADDITEM_FAIL            = 676;
        public const int SM_DEALDELITEM_OK              = 677;
        public const int SM_DEALDELITEM_FAIL            = 678;
        public const int SM_DEALCANCEL                  = 681;
        public const int SM_DEALREMOTEADDITEM           = 682;
        public const int SM_DEALREMOTEDELITEM           = 683;
        public const int SM_DEALCHGGOLD_OK              = 684;
        public const int SM_DEALCHGGOLD_FAIL            = 685;
        public const int SM_DEALREMOTECHGGOLD           = 686;
        public const int SM_DEALSUCCESS                 = 687;
        public const int SM_SENDUSERSTORAGEITEM         = 700;
        public const int SM_STORAGE_OK                  = 701;
        public const int SM_STORAGE_FULL                = 702;
        public const int SM_STORAGE_FAIL                = 703;
        public const int SM_SAVEITEMLIST                = 704;
        public const int SM_TAKEBACKSTORAGEITEM_OK      = 705;
        public const int SM_TAKEBACKSTORAGEITEM_FAIL    = 706;
        public const int SM_TAKEBACKSTORAGEITEM_FULLBAG = 707;
        public const int SM_AREASTATE                   = 708;
        public const int SM_DELITEMS                    = 709;
        public const int SM_READMINIMAP_OK              = 710;
        public const int SM_READMINIMAP_FAIL            = 711;
        public const int SM_SENDUSERMAKEDRUGITEMLIST    = 712;
        public const int SM_MAKEDRUG_SUCCESS            = 713;
        public const int SM_MAKEDRUG_FAIL               = 714;
        public const int SM_ALLOWPOWERHIT               = 715;
        public const int SM_NORMALEFFECT                = 716;
        public const int SM_CHANGEGUILDNAME             = 750;
        public const int SM_SENDUSERSTATE               = 751;
        public const int SM_SUBABILITY                  = 752;
        public const int SM_OPENGUILDDLG                = 753;
        public const int SM_OPENGUILDDLG_FAIL           = 754;
        public const int SM_SENDGUILDHOME               = 755;
        public const int SM_SENDGUILDMEMBERLIST         = 756;
        public const int SM_GUILDADDMEMBER_OK           = 757;
        public const int SM_GUILDADDMEMBER_FAIL         = 758;
        public const int SM_GUILDDELMEMBER_OK           = 759;
        public const int SM_GUILDDELMEMBER_FAIL         = 760;
        public const int SM_GUILDRANKUPDATE_FAIL        = 761;
        public const int SM_BUILDGUILD_OK               = 762;
        public const int SM_BUILDGUILD_FAIL             = 763;
        public const int SM_DONATE_FAIL                 = 764;
        public const int SM_DONATE_OK                   = 765;
        public const int SM_MYSTATUS                    = 766;
        public const int SM_MENU_OK                     = 767;
        public const int SM_GUILDMAKEALLY_OK            = 768;
        public const int SM_GUILDMAKEALLY_FAIL          = 769;
        public const int SM_GUILDBREAKALLY_OK           = 770;
        public const int SM_GUILDBREAKALLY_FAIL         = 771;
        public const int SM_DLGMSG                      = 772;
        public const int SM_SPACEMOVE_HIDE              = 800;
        public const int SM_SPACEMOVE_SHOW              = 801;
        public const int SM_RECONNECT                   = 802;
        public const int SM_GHOST                       = 803;
        public const int SM_SHOWEVENT                   = 804;
        public const int SM_HIDEEVENT                   = 805;
        public const int SM_SPACEMOVE_HIDE2             = 806;
        public const int SM_SPACEMOVE_SHOW2             = 807;
        public const int SM_TIMECHECK_MSG               = 810;
        public const int SM_ADJUST_BONUS                = 811;
        public const int SM_FRIEND_DELETE               = 812;
        public const int SM_FRIEND_INFO                 = 813;
        public const int SM_FRIEND_RESULT               = 814;
        public const int SM_TAG_ALARM                   = 815;
        public const int SM_TAG_LIST                    = 816;
        public const int SM_TAG_INFO                    = 817;
        public const int SM_TAG_REJECT_LIST             = 818;
        public const int SM_TAG_REJECT_ADD              = 819;
        public const int SM_TAG_REJECT_DELETE           = 820;
        public const int SM_TAG_RESULT                  = 821;
        public const int SM_USER_INFO                   = 822;
        public const int SM_OPENHEALTH                  = 1100;
        public const int SM_CLOSEHEALTH                 = 1101;
        public const int SM_BREAKWEAPON                 = 1102;
        public const int SM_INSTANCEHEALGUAGE           = 1103;
        public const int SM_CHANGEFACE                  = 1104;
        public const int SM_NEXTTIME_PASSWORD           = 1105;
        public const int SM_CHECK_CLIENTVALID           = 1106;
        public const int SM_PLAYDICE                    = 1200;
        public const int SM_GROUPPOS                    = 1312;

        // ---- 客户端上行消息（Client -> Mir200，DB 服务器只做识别） (87) ----
        public const int CM_PROTOCOL                    = 2000;
        public const int CM_IDPASSWORD                  = 2001;
        public const int CM_ADDNEWUSER                  = 2002;
        public const int CM_CHANGEPASSWORD              = 2003;
        public const int CM_UPDATEUSER                  = 2004;
        public const int CM_QUERYCHR                    = 100;
        public const int CM_NEWCHR                      = 101;
        public const int CM_DELCHR                      = 102;
        public const int CM_SELCHR                      = 103;
        public const int CM_SELECTSERVER                = 104;
        public const int CM_THROW                       = 3005;
        public const int CM_TURN                        = 3010;
        public const int CM_WALK                        = 3011;
        public const int CM_SITDOWN                     = 3012;
        public const int CM_RUN                         = 3013;
        public const int CM_HIT                         = 3014;
        public const int CM_HEAVYHIT                    = 3015;
        public const int CM_BIGHIT                      = 3016;
        public const int CM_SPELL                       = 3017;
        public const int CM_POWERHIT                    = 3018;
        public const int CM_LONGHIT                     = 3019;
        public const int CM_WIDEHIT                     = 3024;
        public const int CM_FIREHIT                     = 3025;
        public const int CM_SAY                         = 3030;
        public const int CM_CROSSHIT                    = 3035;
        public const int CM_QUERYUSERNAME               = 80;
        public const int CM_QUERYBAGITEMS               = 81;
        public const int CM_QUERYUSERSTATE              = 82;
        public const int CM_DROPITEM                    = 1000;
        public const int CM_PICKUP                      = 1001;
        public const int CM_OPENDOOR                    = 1002;
        public const int CM_TAKEONITEM                  = 1003;
        public const int CM_TAKEOFFITEM                 = 1004;
        public const int CM_EXCHGTAKEONITEM             = 1005;
        public const int CM_EAT                         = 1006;
        public const int CM_BUTCH                       = 1007;
        public const int CM_MAGICKEYCHANGE              = 1008;
        public const int CM_SOFTCLOSE                   = 1009;
        public const int CM_CLICKNPC                    = 1010;
        public const int CM_MERCHANTDLGSELECT           = 1011;
        public const int CM_MERCHANTQUERYSELLPRICE      = 1012;
        public const int CM_USERSELLITEM                = 1013;
        public const int CM_USERBUYITEM                 = 1014;
        public const int CM_USERGETDETAILITEM           = 1015;
        public const int CM_DROPGOLD                    = 1016;
        public const int CM_TEST                        = 1017;
        public const int CM_LOGINNOTICEOK               = 1018;
        public const int CM_GROUPMODE                   = 1019;
        public const int CM_CREATEGROUP                 = 1020;
        public const int CM_ADDGROUPMEMBER              = 1021;
        public const int CM_DELGROUPMEMBER              = 1022;
        public const int CM_USERREPAIRITEM              = 1023;
        public const int CM_MERCHANTQUERYREPAIRCOST     = 1024;
        public const int CM_DEALTRY                     = 1025;
        public const int CM_DEALADDITEM                 = 1026;
        public const int CM_DEALDELITEM                 = 1027;
        public const int CM_DEALCANCEL                  = 1028;
        public const int CM_DEALCHGGOLD                 = 1029;
        public const int CM_DEALEND                     = 1030;
        public const int CM_USERSTORAGEITEM             = 1031;
        public const int CM_USERTAKEBACKSTORAGEITEM     = 1032;
        public const int CM_WANTMINIMAP                 = 1033;
        public const int CM_USERMAKEDRUGITEM            = 1034;
        public const int CM_OPENGUILDDLG                = 1035;
        public const int CM_GUILDHOME                   = 1036;
        public const int CM_GUILDMEMBERLIST             = 1037;
        public const int CM_GUILDADDMEMBER              = 1038;
        public const int CM_GUILDDELMEMBER              = 1039;
        public const int CM_GUILDUPDATENOTICE           = 1040;
        public const int CM_GUILDUPDATERANKINFO         = 1041;
        public const int CM_SPEEDHACKUSER               = 1042;
        public const int CM_ADJUST_BONUS                = 1043;
        public const int CM_GUILDMAKEALLY               = 1044;
        public const int CM_GUILDBREAKALLY              = 1045;
        public const int CM_FRIEND_ADD                  = 1046;
        public const int CM_FRIEND_DELETE               = 1047;
        public const int CM_FRIEND_EDIT                 = 1048;
        public const int CM_FRIEND_LIST                 = 1049;
        public const int CM_TAG_ADD                     = 1050;
        public const int CM_TAG_DELETE                  = 1051;
        public const int CM_TAG_SETINFO                 = 1052;
        public const int CM_TAG_LIST                    = 1053;
        public const int CM_TAG_NOTREADCOUNT            = 1054;
        public const int CM_TAG_REJECT_LIST             = 1055;
        public const int CM_TAG_REJECT_ADD              = 1056;
        public const int CM_TAG_REJECT_DELETE           = 1057;
        public const int CM_CLIENT_CHECKTIME            = 1100;

        // ---- DB 服务器命令码（Mir200 / LogSrv -> DB） (37) ----
        public const int DB_LOADHUMANRCD                = 100;
        public const int DB_SAVEHUMANRCD                = 101;
        public const int DB_SAVEANDCHANGE               = 102;
        public const int DB_IDPASSWD                    = 103;
        public const int DB_NEWUSERID                   = 104;
        public const int DB_CHANGEPASSWD                = 105;
        public const int DB_QUERYCHR                    = 106;
        public const int DB_NEWCHR                      = 107;
        public const int DB_GETOTHERNAMES               = 108;
        public const int DB_ISVALIDUSER                 = 111;
        public const int DB_DELCHR                      = 112;
        public const int DB_ISVALIDUSERWITHID           = 113;
        public const int DB_CONNECTIONOPEN              = 114;
        public const int DB_CONNECTIONCLOSE             = 115;
        public const int DB_SAVELOGO                    = 116;
        public const int DB_GETACCOUNT                  = 117;
        public const int DB_SAVESPECFEE                 = 118;
        public const int DB_SAVELOGO2                   = 119;
        public const int DB_GETSERVER                   = 120;
        public const int DB_CHANGESERVER                = 121;
        public const int DB_LOGINCLOSEUSER              = 122;
        public const int DB_RUNCLOSEUSER                = 123;
        public const int DB_UPDATEUSERINFO              = 124;
        public const int DB_FRIEND_LIST                 = 125;
        public const int DB_FRIEND_ADD                  = 126;
        public const int DB_FRIEND_DELETE               = 127;
        public const int DB_FRIEND_OWNLIST              = 128;
        public const int DB_FRIEND_EDIT                 = 129;
        public const int DB_TAG_ADD                     = 130;
        public const int DB_TAG_DELETE                  = 131;
        public const int DB_TAG_DELETEALL               = 132;
        public const int DB_TAG_LIST                    = 133;
        public const int DB_TAG_SETINFO                 = 134;
        public const int DB_TAG_REJECT_ADD              = 135;
        public const int DB_TAG_REJECT_DELETE           = 136;
        public const int DB_TAG_REJECT_LIST             = 137;
        public const int DB_TAG_NOTREADCOUNT            = 138;

        // ---- DB 服务器响应码（DB -> Mir200 / LogSrv） (24) ----
        public const int DBR_LOADHUMANRCD               = 1100;
        public const int DBR_SAVEHUMANRCD               = 1101;
        public const int DBR_IDPASSWD                   = 1103;
        public const int DBR_NEWUSERID                  = 1104;
        public const int DBR_CHANGEPASSWD               = 1105;
        public const int DBR_QUERYCHR                   = 1106;
        public const int DBR_NEWCHR                     = 1107;
        public const int DBR_GETOTHERNAMES              = 1108;
        public const int DBR_ISVALIDUSER                = 1111;
        public const int DBR_DELCHR                     = 1112;
        public const int DBR_ISVALIDUSERWITHID          = 1113;
        public const int DBR_GETACCOUNT                 = 1117;
        public const int DBR_GETSERVER                  = 1200;
        public const int DBR_CHANGESERVER               = 1201;
        public const int DBR_UPDATEUSERINFO             = 1202;
        public const int DBR_FRIEND_LIST                = 1203;
        public const int DBR_FRIEND_WONLIST             = 1204;
        public const int DBR_FRIEND_RESULT              = 1205;
        public const int DBR_TAG_LIST                   = 1206;
        public const int DBR_TAG_REJECT_LIST            = 1207;
        public const int DBR_TAG_NOTREADCOUNT           = 1208;
        public const int DBR_TAG_RESULT                 = 1209;
        public const int DBR_FAIL                       = 2000;
        public const int DBR_NONE                       = 2000;

        // ---- ID 服务器消息（LogSrv <-> DB） (32) ----
        public const int ISM_PASSWDSUCCESS              = 100;
        public const int ISM_CANCELADMISSION            = 101;
        public const int ISM_USERCLOSED                 = 102;
        public const int ISM_USERCOUNT                  = 103;
        public const int ISM_TOTALUSERCOUNT             = 104;
        public const int ISM_SHIFTVENTURESERVER         = 110;
        public const int ISM_ACCOUNTEXPIRED             = 111;
        public const int ISM_GAMETIMEOFTIMECARDUSER     = 112;
        public const int ISM_USAGEINFORMATION           = 113;
        public const int ISM_USERSERVERCHANGE           = 200;
        public const int ISM_USERLOGON                  = 201;
        public const int ISM_USERLOGOUT                 = 202;
        public const int ISM_WHISPER                    = 203;
        public const int ISM_SYSOPMSG                   = 204;
        public const int ISM_ADDGUILD                   = 205;
        public const int ISM_DELGUILD                   = 206;
        public const int ISM_RELOADGUILD                = 207;
        public const int ISM_GUILDMSG                   = 208;
        public const int ISM_CHATPROHIBITION            = 209;
        public const int ISM_CHATPROHIBITIONCANCEL      = 210;
        public const int ISM_CHANGECASTLEOWNER          = 211;
        public const int ISM_RELOADCASTLEINFO           = 212;
        public const int ISM_RELOADADMIN                = 213;
        public const int ISM_FRIEND_INFO                = 214;
        public const int ISM_FRIEND_DELETE              = 215;
        public const int ISM_FRIEND_OPEN                = 216;
        public const int ISM_FRIEND_CLOSE               = 217;
        public const int ISM_FRIEND_RESULT              = 218;
        public const int ISM_TAG_SEND                   = 219;
        public const int ISM_TAG_RESULT                 = 220;
        public const int ISM_USER_INFO                  = 221;
        public const int ISM_CHANGESERVERRECIEVEOK      = 222;

        // ---- 账号服务器上行（AccountServer 客户端 -> DB AccServer） (9) ----
        public const int MSM_LOGIN                      = 1;
        public const int MSM_GETUSERKEY                 = 100;
        public const int MSM_SELECTUSERKEY              = 101;
        public const int MSM_GETGROUPKEY                = 102;
        public const int MSM_SELECTGROUPKEY             = 103;
        public const int MSM_UPDATEFEERCD               = 120;
        public const int MSM_DELETEFEERCD               = 121;
        public const int MSM_ADDFEERCD                  = 122;
        public const int MSM_GETTIMEOUTLIST             = 123;

        // ---- 账号服务器下行（DB AccServer -> AccountServer 客户端） (7) ----
        public const int MCM_PASSWDSUCCESS              = 10;
        public const int MCM_PASSWDFAIL                 = 11;
        public const int MCM_IDONUSE                    = 12;
        public const int MCM_GETFEERCD                  = 1000;
        public const int MCM_ADDFEERCD                  = 1001;
        public const int MCM_ENDTIMEOUT                 = 1002;
        public const int MCM_ONUSETIMEOUT               = 1003;

        // ---- 结构尺寸常量 (7) ----
        public const int DEFBLOCKSIZE                   = 16;  // 消息头经 6-bit 编码后的长度（TDefaultMessage 12 B -> 16 字符）
        public const int MAXBAGITEM                     = 46;  // 背包格数
        public const int MAXHORSEBAG                    = 30;  // 马包格数
        public const int MAXUSERMAGIC                   = 20;  // 已学魔法数
        public const int MAXSAVEITEM                    = 50;  // 仓库格数
        public const int MAXQUESTINDEXBYTE              = 24;  // 任务索引字节数
        public const int MAXQUESTBYTE                   = 176;  // 任务字节数

        // ---- 全局变量 ----
        public static bool BoEnableNewChar = true;
        public static bool BoKoreaVersion = false;
        public static bool AutoClean = false;
        public static int HackCountQueryChr = 0;
        public static int HackCountNewChr = 0;
        public static int HackCountDelChr = 0;
        public static int HackCountSelChr = 0;
        public static int HackCountErrorPacket1 = 0;
        public static int HackCountErrorPacket2 = 0;
        public static int HackCountErrorPacket3 = 0;
        public static int HackCountErrorPacket4 = 0;
        public static int HackCountErrorPacket5 = 0;
        public static string ServerName = "DBServer";
    }

    // ======================================================================
    // TAdmission — Pack=1（与 M2 对齐）
    // ======================================================================
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TAdmission
    {
        public ShortString14 usrid;
        public ShortString15 ipaddr;
        public int Certification;
        public int PayMode;         // 0:free 1:pay
        [MarshalAs(UnmanagedType.U1)]
        public bool Selected;
        public int AvailableMode;   // 1..4
        public int ClientVersion;
    }

    // ======================================================================
    // TDefaultMessage — Pack=4（与 M2 对齐，12 字节）
    // ======================================================================
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TDefaultMessage
    {
        public int Recog;
        public ushort Ident;
        public ushort Param;
        public ushort Tag;
        public ushort Series;
    }

    public static class DefaultMessageHelper
    {
        public static TDefaultMessage Make(int recog, ushort ident, ushort param, ushort tag, ushort series)
        {
            return new TDefaultMessage { Recog = recog, Ident = ident, Param = param, Tag = tag, Series = series };
        }

        public static TDefaultMessage Decode(byte[] buf)
        {
            return new TDefaultMessage
            {
                Recog = BitConverter.ToInt32(buf, 0),
                Ident = BitConverter.ToUInt16(buf, 4),
                Param = BitConverter.ToUInt16(buf, 6),
                Tag = BitConverter.ToUInt16(buf, 8),
                Series = BitConverter.ToUInt16(buf, 10)
            };
        }

        /// <summary>
        /// 台湾 EDCode.pas:151 EncodeMessage —— 先把 TDefaultMessage(12 字节) Move 到缓冲，
        /// 再 Encode6BitBuf(12 字节) 编出 DEFBLOCKSIZE=16 个字符。
        /// 所以这里必须只产出 12 字节，多补 4 个 0 会编码成 21+ 字符，报文头长度就错了。
        /// </summary>
        public static byte[] Encode(TDefaultMessage msg)
        {
            byte[] buf = new byte[Marshal.SizeOf<TDefaultMessage>()];   // = 12
            BitConverter.GetBytes(msg.Recog).CopyTo(buf, 0);
            BitConverter.GetBytes(msg.Ident).CopyTo(buf, 4);
            BitConverter.GetBytes(msg.Param).CopyTo(buf, 6);
            BitConverter.GetBytes(msg.Tag).CopyTo(buf, 8);
            BitConverter.GetBytes(msg.Series).CopyTo(buf, 10);
            return buf;
        }
    }

    // ======================================================================
    // TAbility — Pack=4（与 M2 对齐，非 EI 版）
    // ======================================================================
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TAbility
    {
        public byte Level;
        public byte reserved1;
        public ushort AC;
        public ushort MAC;
        public ushort DC;
        public ushort MC;
        public ushort SC;
        public ushort HP;
        public ushort MP;
        public ushort MaxHP;
        public ushort MaxMP;
        public byte ExpCount;
        public byte ExpMaxCount;
        public uint Exp;
        public uint MaxExp;
        public ushort Weight;
        public ushort MaxWeight;
        public byte WearWeight;
        public byte MaxWearWeight;
        public byte HandWeight;
        public byte MaxHandWeight;
    }

    // ======================================================================
    // TNakedAbility — Pack=4（与 M2 对齐）
    // ======================================================================
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct TNakedAbility
    {
        public ushort DC;
        public ushort MC;
        public ushort SC;
        public ushort AC;
        public ushort MAC;
        public ushort HP;
        public ushort MP;
        public ushort Hit;
        public ushort Speed;
        public ushort Reserved;
    }

    // ======================================================================
    // TUserItem — Pack=1，40 字节
    // 4(MakeIndex) + 2(Index) + 2(Dura) + 2(DuraMax) + 14(Desc) + 3(ColorRGB) + 13(Prefix) = 40
    // 台湾 Grobal2.pas:205-225 定义；原注释写「70 字节」是错的
    // ======================================================================
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TUserItem
    {
        public int MakeIndex;
        public ushort Index;
        public ushort Dura;
        public ushort DuraMax;
        public Bytes14 Desc;
        public byte ColorR;
        public byte ColorG;
        public byte ColorB;
        public Bytes13 Prefix;
    }
}
