using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace MirClient
{
    /// <summary>
    /// 台湾 <c>ClMain.pas@80</c> 的 TConnectionStep，四态。
    /// </summary>
    public enum ConnStep
    {
        Login = 0,     // cnsLogin    已连登录网关，等 CM_PROTOCOL / CM_IDPASSWORD
        SelChr = 1,    // cnsSelChr   已连选角服，等 CM_QUERYCHR 回包
        ReSelChr = 2,  // cnsReSelChr 重选角
        Play = 3       // cnsPlay     已连游戏服，等公告
    }

    /// <summary>
    /// 台湾客户端消息号（<c>Common\Grobal2.pas</c> 逐值对照，行号见注释）。
    /// 全部 220 个 SM_ 与 87 个 CM_ 均由 Grobal2.pas 常量段直接抽取生成，
    /// 不含任何推导或记忆值；同名不同值的情况按原文分别保留。
    /// </summary>
    public static class MsgId
    {
        // ===== 上行（客户端 → 服务器），Grobal2.pas@1066-1164 =====
        public const ushort CM_QUERYUSERNAME = 80;   // Grobal2.pas@1099
        public const ushort CM_QUERYBAGITEMS = 81;   // Grobal2.pas@1100
        public const ushort CM_QUERYUSERSTATE = 82;   // Grobal2.pas@1101
        public const ushort CM_QUERYCHR = 100;   // Grobal2.pas@1074
        public const ushort CM_NEWCHR = 101;   // Grobal2.pas@1075
        public const ushort CM_DELCHR = 102;   // Grobal2.pas@1076
        public const ushort CM_SELCHR = 103;   // Grobal2.pas@1077
        public const ushort CM_SELECTSERVER = 104;   // Grobal2.pas@1078
        public const ushort CM_DROPITEM = 1000;   // Grobal2.pas@1103
        public const ushort CM_PICKUP = 1001;   // Grobal2.pas@1104
        public const ushort CM_OPENDOOR = 1002;   // Grobal2.pas@1105
        public const ushort CM_TAKEONITEM = 1003;   // Grobal2.pas@1106
        public const ushort CM_TAKEOFFITEM = 1004;   // Grobal2.pas@1107
        public const ushort CM_EXCHGTAKEONITEM = 1005;   // Grobal2.pas@1108
        public const ushort CM_EAT = 1006;   // Grobal2.pas@1109
        public const ushort CM_BUTCH = 1007;   // Grobal2.pas@1110
        public const ushort CM_MAGICKEYCHANGE = 1008;   // Grobal2.pas@1111
        public const ushort CM_SOFTCLOSE = 1009;   // Grobal2.pas@1112
        public const ushort CM_CLICKNPC = 1010;   // Grobal2.pas@1113
        public const ushort CM_MERCHANTDLGSELECT = 1011;   // Grobal2.pas@1114
        public const ushort CM_MERCHANTQUERYSELLPRICE = 1012;   // Grobal2.pas@1115
        public const ushort CM_USERSELLITEM = 1013;   // Grobal2.pas@1116
        public const ushort CM_USERBUYITEM = 1014;   // Grobal2.pas@1117
        public const ushort CM_USERGETDETAILITEM = 1015;   // Grobal2.pas@1118
        public const ushort CM_DROPGOLD = 1016;   // Grobal2.pas@1119
        public const ushort CM_TEST = 1017;   // Grobal2.pas@1120
        public const ushort CM_LOGINNOTICEOK = 1018;   // Grobal2.pas@1121
        public const ushort CM_GROUPMODE = 1019;   // Grobal2.pas@1122
        public const ushort CM_CREATEGROUP = 1020;   // Grobal2.pas@1123
        public const ushort CM_ADDGROUPMEMBER = 1021;   // Grobal2.pas@1124
        public const ushort CM_DELGROUPMEMBER = 1022;   // Grobal2.pas@1125
        public const ushort CM_USERREPAIRITEM = 1023;   // Grobal2.pas@1126
        public const ushort CM_MERCHANTQUERYREPAIRCOST = 1024;   // Grobal2.pas@1127
        public const ushort CM_DEALTRY = 1025;   // Grobal2.pas@1128
        public const ushort CM_DEALADDITEM = 1026;   // Grobal2.pas@1129
        public const ushort CM_DEALDELITEM = 1027;   // Grobal2.pas@1130
        public const ushort CM_DEALCANCEL = 1028;   // Grobal2.pas@1131
        public const ushort CM_DEALCHGGOLD = 1029;   // Grobal2.pas@1132
        public const ushort CM_DEALEND = 1030;   // Grobal2.pas@1133
        public const ushort CM_USERSTORAGEITEM = 1031;   // Grobal2.pas@1134
        public const ushort CM_USERTAKEBACKSTORAGEITEM = 1032;   // Grobal2.pas@1135
        public const ushort CM_WANTMINIMAP = 1033;   // Grobal2.pas@1136
        public const ushort CM_USERMAKEDRUGITEM = 1034;   // Grobal2.pas@1137
        public const ushort CM_OPENGUILDDLG = 1035;   // Grobal2.pas@1138
        public const ushort CM_GUILDHOME = 1036;   // Grobal2.pas@1139
        public const ushort CM_GUILDMEMBERLIST = 1037;   // Grobal2.pas@1140
        public const ushort CM_GUILDADDMEMBER = 1038;   // Grobal2.pas@1141
        public const ushort CM_GUILDDELMEMBER = 1039;   // Grobal2.pas@1142
        public const ushort CM_GUILDUPDATENOTICE = 1040;   // Grobal2.pas@1143
        public const ushort CM_GUILDUPDATERANKINFO = 1041;   // Grobal2.pas@1144
        public const ushort CM_SPEEDHACKUSER = 1042;   // Grobal2.pas@1145
        public const ushort CM_ADJUST_BONUS = 1043;   // Grobal2.pas@1146
        public const ushort CM_GUILDMAKEALLY = 1044;   // Grobal2.pas@1147
        public const ushort CM_GUILDBREAKALLY = 1045;   // Grobal2.pas@1148
        public const ushort CM_FRIEND_ADD = 1046;   // Grobal2.pas@1150
        public const ushort CM_FRIEND_DELETE = 1047;   // Grobal2.pas@1151
        public const ushort CM_FRIEND_EDIT = 1048;   // Grobal2.pas@1152
        public const ushort CM_FRIEND_LIST = 1049;   // Grobal2.pas@1153
        public const ushort CM_TAG_ADD = 1050;   // Grobal2.pas@1155
        public const ushort CM_TAG_DELETE = 1051;   // Grobal2.pas@1156
        public const ushort CM_TAG_SETINFO = 1052;   // Grobal2.pas@1157
        public const ushort CM_TAG_LIST = 1053;   // Grobal2.pas@1158
        public const ushort CM_TAG_NOTREADCOUNT = 1054;   // Grobal2.pas@1159
        public const ushort CM_TAG_REJECT_LIST = 1055;   // Grobal2.pas@1160
        public const ushort CM_TAG_REJECT_ADD = 1056;   // Grobal2.pas@1161
        public const ushort CM_TAG_REJECT_DELETE = 1057;   // Grobal2.pas@1162
        public const ushort CM_CLIENT_CHECKTIME = 1100;   // Grobal2.pas@1164
        public const ushort CM_PROTOCOL = 2000;   // Grobal2.pas@1066
        public const ushort CM_IDPASSWORD = 2001;   // Grobal2.pas@1067
        public const ushort CM_ADDNEWUSER = 2002;   // Grobal2.pas@1068
        public const ushort CM_CHANGEPASSWORD = 2003;   // Grobal2.pas@1069
        public const ushort CM_UPDATEUSER = 2004;   // Grobal2.pas@1070
        public const ushort CM_THROW = 3005;   // Grobal2.pas@1082
        public const ushort CM_TURN = 3010;   // Grobal2.pas@1083
        public const ushort CM_WALK = 3011;   // Grobal2.pas@1084
        public const ushort CM_SITDOWN = 3012;   // Grobal2.pas@1085
        public const ushort CM_RUN = 3013;   // Grobal2.pas@1086
        public const ushort CM_HIT = 3014;   // Grobal2.pas@1087
        public const ushort CM_HEAVYHIT = 3015;   // Grobal2.pas@1088
        public const ushort CM_BIGHIT = 3016;   // Grobal2.pas@1089
        public const ushort CM_SPELL = 3017;   // Grobal2.pas@1090
        public const ushort CM_POWERHIT = 3018;   // Grobal2.pas@1091
        public const ushort CM_LONGHIT = 3019;   // Grobal2.pas@1092
        public const ushort CM_WIDEHIT = 3024;   // Grobal2.pas@1093
        public const ushort CM_FIREHIT = 3025;   // Grobal2.pas@1094
        public const ushort CM_SAY = 3030;   // Grobal2.pas@1095
        public const ushort CM_CROSSHIT = 3035;   // Grobal2.pas@1097

        // ===== 下行（服务器 → 客户端），Grobal2.pas@811-1061 =====
        public const ushort SM_TEST = 1;   // Grobal2.pas@811
        public const ushort SM_STOPACTIONS = 2;   // Grobal2.pas@813
        public const ushort SM_ACTION_MIN = 5;   // Grobal2.pas@817
        public const ushort SM_THROW = 5;   // Grobal2.pas@818
        public const ushort SM_RUSH = 6;   // Grobal2.pas@819
        public const ushort SM_RUSHKUNG = 7;   // Grobal2.pas@820
        public const ushort SM_FIREHIT = 8;   // Grobal2.pas@821
        public const ushort SM_BACKSTEP = 9;   // Grobal2.pas@822
        public const ushort SM_TURN = 10;   // Grobal2.pas@823
        public const ushort SM_WALK = 11;   // Grobal2.pas@824
        public const ushort SM_SITDOWN = 12;   // Grobal2.pas@825
        public const ushort SM_RUN = 13;   // Grobal2.pas@826
        public const ushort SM_HIT = 14;   // Grobal2.pas@827
        public const ushort SM_HEAVYHIT = 15;   // Grobal2.pas@828
        public const ushort SM_BIGHIT = 16;   // Grobal2.pas@829
        public const ushort SM_SPELL = 17;   // Grobal2.pas@830
        public const ushort SM_POWERHIT = 18;   // Grobal2.pas@831
        public const ushort SM_LONGHIT = 19;   // Grobal2.pas@832
        public const ushort SM_DIGUP = 20;   // Grobal2.pas@833
        public const ushort SM_DIGDOWN = 21;   // Grobal2.pas@834
        public const ushort SM_FLYAXE = 22;   // Grobal2.pas@835
        public const ushort SM_LIGHTING = 23;   // Grobal2.pas@836
        public const ushort SM_WIDEHIT = 24;   // Grobal2.pas@837
        public const ushort SM_ACTION_MAX = 25;   // Grobal2.pas@838
        public const ushort SM_DIE = 26;   // Grobal2.pas@847
        public const ushort SM_ALIVE = 27;   // Grobal2.pas@848
        public const ushort SM_MOVEFAIL = 28;   // Grobal2.pas@849
        public const ushort SM_HIDE = 29;   // Grobal2.pas@850
        public const ushort SM_DISAPPEAR = 30;   // Grobal2.pas@851
        public const ushort SM_STRUCK = 31;   // Grobal2.pas@852
        public const ushort SM_DEATH = 32;   // Grobal2.pas@853
        public const ushort SM_SKELETON = 33;   // Grobal2.pas@854
        public const ushort SM_NOWDEATH = 34;   // Grobal2.pas@855
        public const ushort SM_CROSSHIT = 35;   // Grobal2.pas@840
        public const ushort SM_HEAR = 40;   // Grobal2.pas@857
        public const ushort SM_FEATURECHANGED = 41;   // Grobal2.pas@858
        public const ushort SM_USERNAME = 42;   // Grobal2.pas@859
        public const ushort SM_WINEXP = 44;   // Grobal2.pas@860
        public const ushort SM_LEVELUP = 45;   // Grobal2.pas@861
        public const ushort SM_DAYCHANGING = 46;   // Grobal2.pas@862
        public const ushort SM_LOGON = 50;   // Grobal2.pas@864
        public const ushort SM_NEWMAP = 51;   // Grobal2.pas@865
        public const ushort SM_ABILITY = 52;   // Grobal2.pas@866
        public const ushort SM_HEALTHSPELLCHANGED = 53;   // Grobal2.pas@867
        public const ushort SM_MAPDESCRIPTION = 54;   // Grobal2.pas@868
        public const ushort SM_SYSMESSAGE = 100;   // Grobal2.pas@870
        public const ushort SM_GROUPMESSAGE = 101;   // Grobal2.pas@871
        public const ushort SM_CRY = 102;   // Grobal2.pas@872
        public const ushort SM_WHISPER = 103;   // Grobal2.pas@873
        public const ushort SM_GUILDMESSAGE = 104;   // Grobal2.pas@874
        public const ushort SM_ADDITEM = 200;   // Grobal2.pas@877
        public const ushort SM_BAGITEMS = 201;   // Grobal2.pas@878
        public const ushort SM_DELITEM = 202;   // Grobal2.pas@879
        public const ushort SM_UPDATEITEM = 203;   // Grobal2.pas@880
        public const ushort SM_ADDMAGIC = 210;   // Grobal2.pas@882
        public const ushort SM_SENDMYMAGIC = 211;   // Grobal2.pas@883
        public const ushort SM_DELMAGIC = 212;   // Grobal2.pas@884
        public const ushort SM_VERSION_AVAILABLE = 500;   // Grobal2.pas@886
        public const ushort SM_VERSION_FAIL = 501;   // Grobal2.pas@887
        public const ushort SM_PASSWD_SUCCESS = 502;   // Grobal2.pas@888
        public const ushort SM_PASSWD_FAIL = 503;   // Grobal2.pas@889
        public const ushort SM_NEWID_SUCCESS = 504;   // Grobal2.pas@890
        public const ushort SM_NEWID_FAIL = 505;   // Grobal2.pas@891
        public const ushort SM_CHGPASSWD_SUCCESS = 506;   // Grobal2.pas@892
        public const ushort SM_CHGPASSWD_FAIL = 507;   // Grobal2.pas@893
        public const ushort SM_QUERYCHR = 520;   // Grobal2.pas@894
        public const ushort SM_NEWCHR_SUCCESS = 521;   // Grobal2.pas@895
        public const ushort SM_NEWCHR_FAIL = 522;   // Grobal2.pas@896
        public const ushort SM_DELCHR_SUCCESS = 523;   // Grobal2.pas@897
        public const ushort SM_DELCHR_FAIL = 524;   // Grobal2.pas@898
        public const ushort SM_STARTPLAY = 525;   // Grobal2.pas@899
        public const ushort SM_STARTFAIL = 526;   // Grobal2.pas@900
        public const ushort SM_QUERYCHR_FAIL = 527;   // Grobal2.pas@901
        public const ushort SM_OUTOFCONNECTION = 528;   // Grobal2.pas@902
        public const ushort SM_PASSOK_SELECTSERVER = 529;   // Grobal2.pas@903
        public const ushort SM_SELECTSERVER_OK = 530;   // Grobal2.pas@904
        public const ushort SM_NEEDUPDATE_ACCOUNT = 531;   // Grobal2.pas@905
        public const ushort SM_UPDATEID_SUCCESS = 532;   // Grobal2.pas@906
        public const ushort SM_UPDATEID_FAIL = 533;   // Grobal2.pas@907
        public const ushort SM_PASSOK_WRONGSSN = 534;   // Grobal2.pas@908
        public const ushort SM_NOT_IN_SERVICE = 535;   // Grobal2.pas@909
        public const ushort SM_DROPITEM_SUCCESS = 600;   // Grobal2.pas@912
        public const ushort SM_DROPITEM_FAIL = 601;   // Grobal2.pas@913
        public const ushort SM_ITEMSHOW = 610;   // Grobal2.pas@914
        public const ushort SM_ITEMHIDE = 611;   // Grobal2.pas@915
        public const ushort SM_OPENDOOR_OK = 612;   // Grobal2.pas@916
        public const ushort SM_OPENDOOR_LOCK = 613;   // Grobal2.pas@917
        public const ushort SM_CLOSEDOOR = 614;   // Grobal2.pas@918
        public const ushort SM_TAKEON_OK = 615;   // Grobal2.pas@919
        public const ushort SM_TAKEON_FAIL = 616;   // Grobal2.pas@920
        public const ushort SM_EXCHGTAKEON_OK = 617;   // Grobal2.pas@921
        public const ushort SM_EXCHGTAKEON_FAIL = 618;   // Grobal2.pas@922
        public const ushort SM_TAKEOFF_OK = 619;   // Grobal2.pas@923
        public const ushort SM_TAKEOFF_FAIL = 620;   // Grobal2.pas@924
        public const ushort SM_SENDUSEITEMS = 621;   // Grobal2.pas@925
        public const ushort SM_WEIGHTCHANGED = 622;   // Grobal2.pas@926
        public const ushort SM_CLEAROBJECTS = 633;   // Grobal2.pas@927
        public const ushort SM_CHANGEMAP = 634;   // Grobal2.pas@928
        public const ushort SM_EAT_OK = 635;   // Grobal2.pas@929
        public const ushort SM_EAT_FAIL = 636;   // Grobal2.pas@930
        public const ushort SM_BUTCH = 637;   // Grobal2.pas@931
        public const ushort SM_MAGICFIRE = 638;   // Grobal2.pas@932
        public const ushort SM_MAGICFIRE_FAIL = 639;   // Grobal2.pas@933
        public const ushort SM_MAGIC_LVEXP = 640;   // Grobal2.pas@934
        public const ushort SM_SOUND = 641;   // Grobal2.pas@935
        public const ushort SM_DURACHANGE = 642;   // Grobal2.pas@936
        public const ushort SM_MERCHANTSAY = 643;   // Grobal2.pas@937
        public const ushort SM_MERCHANTDLGCLOSE = 644;   // Grobal2.pas@938
        public const ushort SM_SENDGOODSLIST = 645;   // Grobal2.pas@939
        public const ushort SM_SENDUSERSELL = 646;   // Grobal2.pas@940
        public const ushort SM_SENDBUYPRICE = 647;   // Grobal2.pas@941
        public const ushort SM_USERSELLITEM_OK = 648;   // Grobal2.pas@942
        public const ushort SM_USERSELLITEM_FAIL = 649;   // Grobal2.pas@943
        public const ushort SM_BUYITEM_SUCCESS = 650;   // Grobal2.pas@944
        public const ushort SM_BUYITEM_FAIL = 651;   // Grobal2.pas@945
        public const ushort SM_SENDDETAILGOODSLIST = 652;   // Grobal2.pas@946
        public const ushort SM_GOLDCHANGED = 653;   // Grobal2.pas@947
        public const ushort SM_CHANGELIGHT = 654;   // Grobal2.pas@948
        public const ushort SM_LAMPCHANGEDURA = 655;   // Grobal2.pas@949
        public const ushort SM_CHANGENAMECOLOR = 656;   // Grobal2.pas@950
        public const ushort SM_CHARSTATUSCHANGED = 657;   // Grobal2.pas@951
        public const ushort SM_SENDNOTICE = 658;   // Grobal2.pas@952
        public const ushort SM_GROUPMODECHANGED = 659;   // Grobal2.pas@953
        public const ushort SM_CREATEGROUP_OK = 660;   // Grobal2.pas@954
        public const ushort SM_CREATEGROUP_FAIL = 661;   // Grobal2.pas@955
        public const ushort SM_GROUPADDMEM_OK = 662;   // Grobal2.pas@956
        public const ushort SM_GROUPDELMEM_OK = 663;   // Grobal2.pas@957
        public const ushort SM_GROUPADDMEM_FAIL = 664;   // Grobal2.pas@958
        public const ushort SM_GROUPDELMEM_FAIL = 665;   // Grobal2.pas@959
        public const ushort SM_GROUPCANCEL = 666;   // Grobal2.pas@960
        public const ushort SM_GROUPMEMBERS = 667;   // Grobal2.pas@961
        public const ushort SM_SENDUSERREPAIR = 668;   // Grobal2.pas@962
        public const ushort SM_USERREPAIRITEM_OK = 669;   // Grobal2.pas@963
        public const ushort SM_USERREPAIRITEM_FAIL = 670;   // Grobal2.pas@964
        public const ushort SM_SENDREPAIRCOST = 671;   // Grobal2.pas@965
        public const ushort SM_DEALMENU = 673;   // Grobal2.pas@966
        public const ushort SM_DEALTRY_FAIL = 674;   // Grobal2.pas@967
        public const ushort SM_DEALADDITEM_OK = 675;   // Grobal2.pas@968
        public const ushort SM_DEALADDITEM_FAIL = 676;   // Grobal2.pas@969
        public const ushort SM_DEALDELITEM_OK = 677;   // Grobal2.pas@970
        public const ushort SM_DEALDELITEM_FAIL = 678;   // Grobal2.pas@971
        public const ushort SM_DEALCANCEL = 681;   // Grobal2.pas@974
        public const ushort SM_DEALREMOTEADDITEM = 682;   // Grobal2.pas@975
        public const ushort SM_DEALREMOTEDELITEM = 683;   // Grobal2.pas@976
        public const ushort SM_DEALCHGGOLD_OK = 684;   // Grobal2.pas@977
        public const ushort SM_DEALCHGGOLD_FAIL = 685;   // Grobal2.pas@978
        public const ushort SM_DEALREMOTECHGGOLD = 686;   // Grobal2.pas@979
        public const ushort SM_DEALSUCCESS = 687;   // Grobal2.pas@980
        public const ushort SM_SENDUSERSTORAGEITEM = 700;   // Grobal2.pas@981
        public const ushort SM_STORAGE_OK = 701;   // Grobal2.pas@982
        public const ushort SM_STORAGE_FULL = 702;   // Grobal2.pas@983
        public const ushort SM_STORAGE_FAIL = 703;   // Grobal2.pas@984
        public const ushort SM_SAVEITEMLIST = 704;   // Grobal2.pas@985
        public const ushort SM_TAKEBACKSTORAGEITEM_OK = 705;   // Grobal2.pas@986
        public const ushort SM_TAKEBACKSTORAGEITEM_FAIL = 706;   // Grobal2.pas@987
        public const ushort SM_TAKEBACKSTORAGEITEM_FULLBAG = 707;   // Grobal2.pas@988
        public const ushort SM_AREASTATE = 708;   // Grobal2.pas@989
        public const ushort SM_DELITEMS = 709;   // Grobal2.pas@990
        public const ushort SM_READMINIMAP_OK = 710;   // Grobal2.pas@991
        public const ushort SM_READMINIMAP_FAIL = 711;   // Grobal2.pas@992
        public const ushort SM_SENDUSERMAKEDRUGITEMLIST = 712;   // Grobal2.pas@993
        public const ushort SM_MAKEDRUG_SUCCESS = 713;   // Grobal2.pas@994
        public const ushort SM_MAKEDRUG_FAIL = 714;   // Grobal2.pas@995
        public const ushort SM_ALLOWPOWERHIT = 715;   // Grobal2.pas@996
        public const ushort SM_NORMALEFFECT = 716;   // Grobal2.pas@997
        public const ushort SM_CHANGEGUILDNAME = 750;   // Grobal2.pas@999
        public const ushort SM_SENDUSERSTATE = 751;   // Grobal2.pas@1000
        public const ushort SM_SUBABILITY = 752;   // Grobal2.pas@1001
        public const ushort SM_OPENGUILDDLG = 753;   // Grobal2.pas@1002
        public const ushort SM_OPENGUILDDLG_FAIL = 754;   // Grobal2.pas@1003
        public const ushort SM_SENDGUILDHOME = 755;   // Grobal2.pas@1004
        public const ushort SM_SENDGUILDMEMBERLIST = 756;   // Grobal2.pas@1005
        public const ushort SM_GUILDADDMEMBER_OK = 757;   // Grobal2.pas@1006
        public const ushort SM_GUILDADDMEMBER_FAIL = 758;   // Grobal2.pas@1007
        public const ushort SM_GUILDDELMEMBER_OK = 759;   // Grobal2.pas@1008
        public const ushort SM_GUILDDELMEMBER_FAIL = 760;   // Grobal2.pas@1009
        public const ushort SM_GUILDRANKUPDATE_FAIL = 761;   // Grobal2.pas@1010
        public const ushort SM_BUILDGUILD_OK = 762;   // Grobal2.pas@1011
        public const ushort SM_BUILDGUILD_FAIL = 763;   // Grobal2.pas@1012
        public const ushort SM_DONATE_FAIL = 764;   // Grobal2.pas@1013
        public const ushort SM_DONATE_OK = 765;   // Grobal2.pas@1014
        public const ushort SM_MYSTATUS = 766;   // Grobal2.pas@1015
        public const ushort SM_MENU_OK = 767;   // Grobal2.pas@1016
        public const ushort SM_GUILDMAKEALLY_OK = 768;   // Grobal2.pas@1017
        public const ushort SM_GUILDMAKEALLY_FAIL = 769;   // Grobal2.pas@1018
        public const ushort SM_GUILDBREAKALLY_OK = 770;   // Grobal2.pas@1019
        public const ushort SM_GUILDBREAKALLY_FAIL = 771;   // Grobal2.pas@1020
        public const ushort SM_DLGMSG = 772;   // Grobal2.pas@1021
        public const ushort SM_SPACEMOVE_HIDE = 800;   // Grobal2.pas@1023
        public const ushort SM_SPACEMOVE_SHOW = 801;   // Grobal2.pas@1024
        public const ushort SM_RECONNECT = 802;   // Grobal2.pas@1025
        public const ushort SM_GHOST = 803;   // Grobal2.pas@1026
        public const ushort SM_SHOWEVENT = 804;   // Grobal2.pas@1027
        public const ushort SM_HIDEEVENT = 805;   // Grobal2.pas@1028
        public const ushort SM_SPACEMOVE_HIDE2 = 806;   // Grobal2.pas@1029
        public const ushort SM_SPACEMOVE_SHOW2 = 807;   // Grobal2.pas@1030
        public const ushort SM_TIMECHECK_MSG = 810;   // Grobal2.pas@1032
        public const ushort SM_ADJUST_BONUS = 811;   // Grobal2.pas@1033
        public const ushort SM_FRIEND_DELETE = 812;   // Grobal2.pas@1035
        public const ushort SM_FRIEND_INFO = 813;   // Grobal2.pas@1036
        public const ushort SM_FRIEND_RESULT = 814;   // Grobal2.pas@1037
        public const ushort SM_TAG_ALARM = 815;   // Grobal2.pas@1039
        public const ushort SM_TAG_LIST = 816;   // Grobal2.pas@1040
        public const ushort SM_TAG_INFO = 817;   // Grobal2.pas@1041
        public const ushort SM_TAG_REJECT_LIST = 818;   // Grobal2.pas@1042
        public const ushort SM_TAG_REJECT_ADD = 819;   // Grobal2.pas@1043
        public const ushort SM_TAG_REJECT_DELETE = 820;   // Grobal2.pas@1044
        public const ushort SM_TAG_RESULT = 821;   // Grobal2.pas@1045
        public const ushort SM_USER_INFO = 822;   // Grobal2.pas@1047
        public const ushort SM_ACTION2_MIN = 1000;   // Grobal2.pas@842
        public const ushort SM_ACTION2_MAX = 1099;   // Grobal2.pas@845
        public const ushort SM_OPENHEALTH = 1100;   // Grobal2.pas@1051
        public const ushort SM_CLOSEHEALTH = 1101;   // Grobal2.pas@1052
        public const ushort SM_BREAKWEAPON = 1102;   // Grobal2.pas@1053
        public const ushort SM_INSTANCEHEALGUAGE = 1103;   // Grobal2.pas@1054
        public const ushort SM_CHANGEFACE = 1104;   // Grobal2.pas@1055
        public const ushort SM_NEXTTIME_PASSWORD = 1105;   // Grobal2.pas@1056
        public const ushort SM_CHECK_CLIENTVALID = 1106;   // Grobal2.pas@1057
        public const ushort SM_PLAYDICE = 1200;   // Grobal2.pas@1059
        public const ushort SM_GROUPPOS = 1312;   // Grobal2.pas@1061
    }

    /// <summary>一条已解码的下行消息。</summary>
    public struct MirMsg
    {
        public DefaultMessage Head;
        /// <summary>body 原始串（仍是 6bit 编码，需按需 DecodeString）。</summary>
        public string Body;
        public ushort Ident => Head.Ident;
    }

    /// <summary>
    /// 台湾 <c>Client\ClMain.pas</c> 中 TCSocket 一层的 1:1 复刻：
    /// 连接、信封、分帧、解码、四态状态机、全部 Send*。
    /// </summary>
    public sealed class MirSocket
    {
        // ---------- 状态 ----------
        public ConnStep Step = ConnStep.Login;
        public bool ServerConnected;
        /// <summary>台湾 BoOneClick：一键换连用同一条连接切服。
        /// ClMain.pas@976 初始化就是 `BoOneClick := FALSE; OneClickMode := toNone`，只有带 3 个命令行参数
        /// （@989-1007）启动时才置 TRUE。所以正常启动走的是 not BoOneClick 分支：断开后重连到目标服。</summary>
        public bool BoOneClick = false;
        /// <summary>台湾 BoServerChanging：换服中。</summary>
        public bool BoServerChanging;
        /// <summary>台湾 BoWellLogin：已提交过账号密码。</summary>
        public bool BoWellLogin;

        public string LoginId = string.Empty;
        public string LoginPasswd = string.Empty;
        public string CharName = string.Empty;
        public string ServerName = string.Empty;
        /// <summary>台湾 ClMain.pas@3039 MakeNewId：最近一次提交的注册账号，SM_NEWID_FAIL(Recog=0) 的提示文案要用。</summary>
        public string MakeNewId = string.Empty;

        /// <summary>台湾 ClientVersion := VERSION_YEAR*10000+VERSION_MON*100+VERSION_DAY（ClMain.pas@844，常量 @24-26 = 2003/4/22）。</summary>
        public int ClientVersion = 20030422;
        /// <summary>台湾 Certification，由 SM_SELECTSERVER_OK 下发。</summary>
        public int Certification;
        /// <summary>本地文件校验和（台湾 pLocalFileCheckSum^），本地暂无，留 0。</summary>
        public int LocalFileCheckSum;

        public string Address = "127.0.0.1";
        public int Port = 7000;

        // ---------- 事件 ----------
        public event Action<MirMsg> OnMessage;
        /// <summary>台湾 ClMain.pas@3791-3816：'+' 前缀 checkcode（tagstr, 剩余 data）。</summary>
        public event Action<string, string> OnCheckCode;
        public event Action OnConnected;
        public event Action OnDisconnected;

        // ---------- 内部 ----------
        private TcpClient _client;
        private NetworkStream _stream;
        private readonly object _lk = new object();
        private byte[] _rx = new byte[8192];
        private System.Threading.Thread _rxThread;   // 独立阻塞读线程
        private volatile bool _rxRunning;
        private volatile bool _peerClosed;           // 读线程发现对端关闭，交给 Pump 处理状态变更
        // 代次 token：登录链路会 Close 旧连接再 Connect 新连接（登录服7000 → 选角服7100 → 游戏服7200）。
        // 旧连接被关时它那个仍在阻塞读的线程会抛异常，若无条件置 _peerClosed，就会把刚建立的新连接
        // 判成「已断开」——表现为选服后立刻「连接已断开 / 未连接服务器，开始被忽略」，进不去游戏。
        // 每次启动读线程/关闭连接都自增，线程只在「自己的代次仍是当前代次」时才允许置断线标志。
        private volatile int _rxGen;
        private readonly StringBuilder _soc = new StringBuilder();   // 台湾 SocStr
        private string _buf = string.Empty;                          // 台湾 BufferStr
        private int _code = 1;                                        // 上行轮转 1..9

        public bool IsConnected => _client != null && _client.Connected && ServerConnected;

        // ==========================================================
        //  连接（台湾 CSocket.Active := TRUE / FALSE）
        // ==========================================================

        public void Connect(string addr, int port)
        {
            Close();
            Address = addr;
            Port = port;
            try
            {
                _client = new TcpClient();
                _client.NoDelay = true;
                _client.BeginConnect(addr, port, OnConnectCb, null);
            }
            catch (Exception ex)
            {
                Log($"Connect fail {addr}:{port} {ex.Message}");
                _client = null;
            }
        }

        private void OnConnectCb(IAsyncResult ar)
        {
            try
            {
                TcpClient c = _client;
                if (c == null) return;
                c.EndConnect(ar);
                _stream = c.GetStream();
                lock (_lk)
                {
                    _soc.Clear();
                    _buf = string.Empty;
                }
                ServerConnected = true;
                _peerClosed = false;
                StartRxThread();
                Log($"connected {Address}:{Port} step={Step}");
                HandleConnectSuccess();   // 台湾 CSocketConnect@2909-2951
            }
            catch (Exception ex)
            {
                Log($"connect error {ex.Message}");
                ServerConnected = false;
                OnDisconnected?.Invoke();
            }
        }

        /// <summary>台湾 CSocketConnect@2909-2951 的四态状态机。</summary>
        private void HandleConnectSuccess()
        {
            OnConnected?.Invoke();

            if (Step == ConnStep.Login)
            {
                SendVersionNumber();      // @2928-2929
            }
            else if (Step == ConnStep.SelChr)
            {
                SendQueryChr();           // @2931-2933（配也由调用方调 OpenLoginDoor）
            }
            else if (Step == ConnStep.ReSelChr)
            {
                SendQueryChr();           // @2935-2938
            }
            else if (Step == ConnStep.Play)
            {
                SendRunLogin();           // @2939-2947
            }

            lock (_lk) { _soc.Clear(); _buf = string.Empty; }   // @2949
        }

        public void Close()
        {
            _rxRunning = false;
            _rxGen++;                 // 让旧读线程立刻失效，它随后抛出的异常不再被认作断线
            _rxThread = null;
            _peerClosed = false;      // 主动关闭是预期路径，不能留下断线标志给下一条连接
            ServerConnected = false;
            try { _stream?.Close(); } catch { }
            try { _client?.Close(); } catch { }
            _stream = null;
            _client = null;
        }

        // ==========================================================
        //  接收：CSocketRead@2974-2992 + ClMain@3623-3642 消费循环
        // ==========================================================

        /// <summary>
        /// 启动独立阻塞读线程（台湾 CSocketRead 的真阻塞语义）。
        /// 不能靠 NetworkStream.DataAvailable 轮询：它只看本进程已缓冲的字节，
        /// 在数据被搬进缓冲前一直是 false，表现为登录后收一批包就彻底静默（发包却一直正常）。
        /// </summary>
        private void StartRxThread()
        {
            _rxRunning = true;
            int myGen = ++_rxGen;                 // 本线程专属代次
            NetworkStream st = _stream;           // 一次性捕获，绝不跟随字段漂移
            _rxThread = new System.Threading.Thread(() => RxLoop(myGen, st)) { IsBackground = true, Name = "mir-rx" };
            _rxThread.Start();
        }

        /// <summary>读线程主体：只做「阻塞读 → 剔 '*' → 追加到 _soc」，不碰状态与 UI。</summary>
        private void RxLoop(int myGen, NetworkStream st)
        {
            if (st == null) return;
            while (_rxRunning && myGen == _rxGen)
            {
                int n;
                try
                {
                    n = st.Read(_rx, 0, _rx.Length);   // 阻塞，直到有字节或对端关闭
                }
                catch (Exception ex)
                {
                    // 只有仍属当前代次才认作"当前连接断了"；旧连接被 Close 引发的异常直接静默退出。
                    if (myGen == _rxGen && _rxRunning)
                    {
                        Log($"recv error {ex.Message}");
                        _peerClosed = true;
                    }
                    break;
                }
                if (n <= 0)
                {
                    if (myGen == _rxGen && _rxRunning)
                    {
                        Log($"[net] 对端关闭连接（Read 返回 {n}）");
                        _peerClosed = true;
                    }
                    break;
                }

                string data = Ansi.Encoding.GetString(_rx, 0, n);

                // @2984-2990 CSocketRead 原文：
                //   n := pos('*', data);
                //   if n > 0 then begin
                //      data2 := Copy(data, 1, n-1);
                //      data := data2 + Copy(data, n+1, Length(data));
                //      CSocket.Socket.SendText('*');
                //   end;
                // pos 只取**第一个** '*'，删掉该字符后立刻向网关回一个 '*'（RunGate@981-989 的 512 字节验证码握手）。
                int star = data.IndexOf('*');                                     // @2984
                if (star >= 0)
                {
                    data = data.Substring(0, star) + data.Substring(star + 1);     // @2986-2987
                    try { SendRaw("*"); } catch { }                                // @2989
                }

                lock (_lk) { _soc.Append(data); }   // @2992 SocStr := SocStr + data
            }
        }

        /// <summary>每帧调用一次，等价台湾 ClMain@3625-3642 的定时器消费循环。</summary>
        public void Pump()
        {
            // 台湾 SelChrWaitTimer（@5348 启用、@2740-2741 到点关定时器并发 CM_QUERYCHR）
            if (Step == ConnStep.SelChr && _selChrQueryAt != DateTime.MaxValue && DateTime.UtcNow >= _selChrQueryAt)
            {
                _selChrQueryAt = DateTime.MaxValue;
                SendQueryChr();
            }

            // 接收已移交给独立阻塞读线程（StartRxThread / RxLoop）：NetworkStream 的 DataAvailable
            // 只反映「本进程缓冲里已就绪的字节」，不能当作「对端是否发了包」的判据；靠它轮询会表现为
            // 登录后收一批包就再也收不到任何东西（发包一直正常）。这里只处理读线程标记的断开。
            if (_peerClosed)
            {
                _peerClosed = false;
                HandleDisconnect();
                return;
            }

            // @3625-3642
            string work;
            lock (_lk)
            {
                if (_soc.Length == 0 && _buf.Length == 0) return;
                _buf += _soc.ToString();
                _soc.Clear();
                work = _buf;
            }

            while (work.Length >= 2)
            {
                if (work.IndexOf('!') < 0) break;   // @3631
                string data;
                work = ArrestStringEx(work, '#', '!', out data);   // @3632
                if (!string.IsNullOrEmpty(data))
                {
                    DecodeMessagePacket(data);        // @3633
                }
                else if (work.IndexOf('!') < 0) break;   // @3636
            }

            lock (_lk) { _buf = work; }
        }

        /// <summary>台湾 <c>HUtil32.pas@1080-1124</c> ArrestStringEx 全文语义。</summary>
        public static string ArrestStringEx(string source, char start, char end, out string arrestStr)
        {
            arrestStr = string.Empty;
            if (string.IsNullOrEmpty(source)) return string.Empty;

            bool good = false;
            if (source[0] == start)
            {
                source = source.Substring(1);
                good = true;
            }
            else
            {
                int n = source.IndexOf(start);
                if (n >= 0)
                {
                    source = source.Substring(n + 1);
                    good = true;
                }
            }

            if (good)
            {
                int n = source.IndexOf(end);
                if (n >= 0)
                {
                    arrestStr = source.Substring(0, n);
                    return source.Substring(n + 1);
                }
                return start + source;   // 把 '#' 补回
            }
            else
            {
                int n = source.IndexOf(end);
                if (n >= 0) return source.Substring(n + 1);
                return string.Empty;
            }
        }

        /// <summary>台湾 <c>HUtil32</c> GetValidStr3：取出第一段，返回剩余（不含分隔符）。</summary>
        public static string GetValidStr3(string source, out string dest, params char[] divider)
        {
            dest = string.Empty;
            if (string.IsNullOrEmpty(source)) return string.Empty;
            int n = source.IndexOfAny(divider);
            if (n < 0)
            {
                dest = source;
                return string.Empty;
            }
            dest = source.Substring(0, n);
            return source.Substring(n + 1);
        }

        /// <summary>台湾 <c>ClMain.pas@3774-3830</c> DecodeMessagePacket 的 1:1 复刻。</summary>
        private void DecodeMessagePacket(string datablock)
        {
            if (string.IsNullOrEmpty(datablock)) return;

            // @3788-3817：'+' 开头的 checkcode 帧（PWR/LNG/WID/CRS/FIR/GOOD/FAIL 与速度校验），
            // 按台湾原文交给上层处理（这些 tag 决定剑术能否使用、ActionLock 是否解除）
            if (datablock[0] == '+')
            {
                string data = datablock.Substring(1);                       // @3789 Copy(datablock,2,...)
                data = GetValidStr3(data, out string tagstr, '/');           // @3790
                Diag($"[rx] cmd={tagstr} arg={data}");                        // 台湾此分支无日志，本地补诊断
                OnCheckCode?.Invoke(tagstr, data);                          // @3791-3816
                return;
            }

            // @3819-3826：短包（'=' 前缀 + DIG 为挖宝碎片）
            if (datablock.Length < 16)   // DEFBLOCKSIZE = 16（Grobal2.pas@711）
            {
                if (datablock[0] == '=')
                {
                    string d = datablock.Substring(1);
                    if (d == "DIG") Diag("BoDigFragment = TRUE");
                }
                return;
            }

            string head = datablock.Substring(0, 16);       // @3829
            string body = datablock.Substring(16);          // @3830
            DefaultMessage msg = EdCode.DecodeMessage(head); // @3831

            Diag($"[recv] Ident={msg.Ident} Recog={msg.Recog} Param={msg.Param} Tag={msg.Tag} Series={msg.Series} bodyLen={body.Length} raw={(body.Length > 40 ? body.Substring(0, 40) : body)}");

            MirMsg mm;
            mm.Head = msg;
            mm.Body = body;
            OnMessage?.Invoke(mm);
        }

        private void HandleDisconnect()
        {
            ServerConnected = false;
            Close();
            OnDisconnected?.Invoke();
        }

        // ==========================================================
        //  发送：SendSocket@2996-3006 / SendClientMessage@3008-3014
        // ==========================================================

        /// <summary>台湾 SendSocket：'#' + 轮转码(1..9) + payload + '!'。</summary>
        public void SendSocket(string payload)
        {
            string s = "#" + _code.ToString() + payload + "!";
            _code++;
            if (_code >= 10) _code = 1;
            SendRaw(s);
        }

        /// <summary>裸发（$S/$R/$C、'*' 流控）。</summary>
        public void SendRaw(string s)
        {
            if (_stream == null) return;
            try
            {
                byte[] b = Ansi.GetBytes(s);
                _stream.Write(b, 0, b.Length);
                _stream.Flush();
                Diag("[send] " + s);
            }
            catch (Exception ex)
            {
                Log($"send error {ex.Message}");
                HandleDisconnect();
            }
        }

        /// <summary>台湾 SendClientMessage：MakeDefaultMsg → EncodeMessage → SendSocket。</summary>
        public void SendClientMessage(ushort ident, int recog, ushort param, ushort tag, ushort series)
        {
            DefaultMessage m = DefaultMessage.Make(ident, recog, param, tag, series);
            SendSocket(EdCode.EncodeMessage(m));
        }

        /// <summary>头 + EncodeString(body) 的带载荷发包。</summary>
        public void SendClientMessageEx(ushort ident, string body)
        {
            DefaultMessage m = DefaultMessage.Make(ident, 0, 0, 0, 0);
            SendSocket(EdCode.EncodeMessage(m) + EdCode.EncodeString(body));
        }

        /// <summary>
        /// 台湾 <c>MakeDefaultMsg(Ident, Recog, Param, Tag, Series)</c> + <c>EncodeString(body)</c> 的组合。
        /// ClMain.pas@3204-3490 那一批 SendXXX（SendTakeOnItem / SendSellItem / SendBuyItem /
        /// SendDealAddItem / SendMerchantDlgSelect …）全是这个形状。
        /// </summary>
        public void SendClientMessageBody(ushort ident, int recog, ushort param, ushort tag, ushort series, string body)
        {
            DefaultMessage m = DefaultMessage.Make(ident, recog, param, tag, series);
            SendSocket(EdCode.EncodeMessage(m) + EdCode.EncodeString(body ?? ""));
        }

        /// <summary>
        /// 同 <see cref="SendClientMessageBody"/>，但文本按**台湾原版 ACP（cp950）**编码。
        /// 只用于「玩家自建文本」上行（发言、私聊、组队/行会聊天、角色名），
        /// 不能用于物品名/NPC 名这类服务端 GBK 数据的回传字段。
        /// </summary>
        public void SendClientMessageBodyTw(ushort ident, int recog, ushort param, ushort tag, ushort series, string body)
        {
            DefaultMessage m = DefaultMessage.Make(ident, recog, param, tag, series);
            SendSocket(EdCode.EncodeMessage(m) + EdCode.EncodeStringTw(body ?? ""));
        }

        /// <summary>
        /// 台湾 <c>MakeDefaultMsg(...) + EncodeBuffer(ptr, size)</c> 的形状（SendAdjustBonus@3524、
        /// 以及服务器侧所有 <c>EncodeBuffer</c> 回包的对偶）。
        /// </summary>
        public void SendClientMessageBuf(ushort ident, int recog, ushort param, ushort tag, ushort series, byte[] buf)
        {
            DefaultMessage m = DefaultMessage.Make(ident, recog, param, tag, series);
            SendSocket(EdCode.EncodeMessage(m) + EdCode.Encode6BitBuf(buf, buf.Length));
        }

        /// <summary>
        /// 与 <see cref="SendClientMessageBody"/> 同形，但**调用方自己给已编码好的原始字节**，
        /// 本方法不再做任何 Encoding 转换。
        /// <para>
        /// 用于「一条消息里混着两种编码」的场景：服务端 @ 命令把整串按空格切成 cmd / param，
        /// 而 cmd 来自 M2Server.exe 的编译期字面量（cp950），参数来自 Envir\*.txt（GBK）。
        /// 整串只能发一种编码时总有一半失效，只能按段编好再拼。
        /// </para>
        /// </summary>
        public void SendClientMessageBodyRaw(ushort ident, int recog, ushort param, ushort tag, ushort series, byte[] body)
        {
            DefaultMessage m = DefaultMessage.Make(ident, recog, param, tag, series);
            if (body == null || body.Length == 0) { SendSocket(EdCode.EncodeMessage(m)); return; }
            SendSocket(EdCode.EncodeMessage(m) + EdCode.Encode6BitBuf(body, body.Length));
        }

        // ---------- 各业务发包（ClMain.pas@3016-3121 逐条 1:1） ----------

        /// <summary>@3016-3022 SendVersionNumber。</summary>
        public void SendVersionNumber()
        {
            SendClientMessage(MsgId.CM_PROTOCOL, ClientVersion, 0, 0, 0);
            Diag($"→ CM_PROTOCOL ver={ClientVersion}");
        }

        /// <summary>@3024-3033 SendLogin(uid, passwd)。</summary>
        public void SendLogin(string uid, string passwd)
        {
            LoginId = uid;
            LoginPasswd = passwd;
            BoWellLogin = true;
            SendClientMessageEx(MsgId.CM_IDPASSWORD, uid + "/" + passwd);
            Diag($"→ CM_IDPASSWORD {uid}/{passwd}");
        }

        /// <summary>@3035-3042 SendNewAccount(ue, ua)：CM_ADDNEWUSER 头 + EncodeBuffer(ue) + EncodeBuffer(ua)。
        /// 服务端 LMain.pas@1282 按 size1 := UpInt(148*4/3)=198 硬切 body，所以 ue 段必须恰好是
        /// 148 字节结构体 6bit 编码后的 198 字符，ua 段是 101 字节 → 135 字符。</summary>
        public void SendNewAccount(byte[] ueBuf, byte[] uaBuf, string loginId)
        {
            MakeNewId = loginId;
            DefaultMessage m = DefaultMessage.Make(MsgId.CM_ADDNEWUSER, 0, 0, 0, 0);
            string body = EdCode.Encode6BitBuf(ueBuf, ueBuf.Length)
                        + EdCode.Encode6BitBuf(uaBuf, uaBuf.Length);
            SendSocket(EdCode.EncodeMessage(m) + body);
            Diag($"→ CM_ADDNEWUSER {loginId} body={body.Length}字符"
              + $"（ue {ueBuf.Length}B/{EdCode.Encode6BitBuf(ueBuf, ueBuf.Length).Length}字符, "
              + $"ua {uaBuf.Length}B/{EdCode.Encode6BitBuf(uaBuf, uaBuf.Length).Length}字符）");
        }

        /// <summary>@3045-3051 SendUpdateAccount(ue, ua)：CM_UPDATEUSER 头 + EncodeBuffer(ue) + EncodeBuffer(ua)。
        /// 与 SendNewAccount 完全同形，只换消息号；MakeNewId 也要跟着设（台湾 @3049）。</summary>
        public void SendUpdateAccount(byte[] ueBuf, byte[] uaBuf, string loginId)
        {
            MakeNewId = loginId;
            DefaultMessage m = DefaultMessage.Make(MsgId.CM_UPDATEUSER, 0, 0, 0, 0);
            string body = EdCode.Encode6BitBuf(ueBuf, ueBuf.Length)
                        + EdCode.Encode6BitBuf(uaBuf, uaBuf.Length);
            SendSocket(EdCode.EncodeMessage(m) + body);
            Diag($"→ CM_UPDATEUSER {loginId} body={body.Length}字符");
        }

        /// <summary>@3053-3059 SendSelectServer(svname)。</summary>
        public void SendSelectServer(string svname)
        {
            ServerName = svname;
            SendClientMessageEx(MsgId.CM_SELECTSERVER, svname);
            Diag($"→ CM_SELECTSERVER {svname}");
        }

        /// <summary>@3061-3067 SendChgPw(id, passwd, newpasswd)，Tab 分隔。</summary>
        public void SendChgPw(string id, string passwd, string newpasswd)
        {
            SendClientMessageEx(MsgId.CM_CHANGEPASSWORD, id + "\t" + passwd + "\t" + newpasswd);
        }

        /// <summary>@3069-3075 SendNewChr。</summary>
        public void SendNewChr(string uid, string uname, int hair, int job, int sex)
        {
            SendClientMessageEx(MsgId.CM_NEWCHR, uid + "/" + uname + "/" + hair + "/" + job + "/" + sex);
        }

        /// <summary>@3077-3083 SendQueryChr。</summary>
        public void SendQueryChr()
        {
            SendClientMessageEx(MsgId.CM_QUERYCHR, LoginId + "/" + Certification);
            Diag($"→ CM_QUERYCHR {LoginId}/{Certification}");
        }

        /// <summary>@3085-3091 SendDelChr(chrname)。</summary>
        public void SendDelChr(string chrname)
        {
            SendClientMessageEx(MsgId.CM_DELCHR, chrname);
        }

        /// <summary>@3093-3100 SendSelChr(chrname) —— 「选角色 → 点开始」的发包。</summary>
        public void SendSelChr(string chrname)
        {
            CharName = chrname;
            SendClientMessageEx(MsgId.CM_SELCHR, LoginId + "/" + chrname);
            Diag($"→ CM_SELCHR {LoginId}/{chrname}");
        }

        /// <summary>@3102-3121 SendRunLogin —— cnsPlay 连上后的身份确认串。</summary>
        public void SendRunLogin()
        {
            int cert = Certification;
            string s = "**" + LoginId + "/" + CharName + "/" + cert + "/"
                     + ClientVersion + "/"
                     + (cert ^ unchecked((int)0xF2E44FFF)) + "/"
                     + LocalFileCheckSum + "/"
                     + (cert ^ unchecked((int)0xA4A5B277)) + "/0";
            SendSocket(EdCode.EncodeString(s));
            Diag("→ RunLogin " + s);
        }

        /// <summary>点「确定」关公告 → CM_LOGINNOTICEOK。</summary>
        public void SendLoginNoticeOk()
        {
            SendClientMessage(MsgId.CM_LOGINNOTICEOK, 0, 0, 0, 0);
            Diag("→ CM_LOGINNOTICEOK");
        }

        // ==========================================================
        //  换连（台湾 ClientGetPasswdSuccess@5317 / ClientGetStartPlay@5406）
        // ==========================================================

        /// <summary>SM_PASSWD_SUCCESS 后改连选角服。</summary>
        public void SwitchToSelChr(string addr, int port)
        {
            if (BoOneClick)
            {
                // @5329-5332：SendText('$S' + runaddr + '/' + runport + '%')，LoginGate 随后把这条连接交给 SelChrGate
                SendRaw("$S" + addr + "/" + port + "%");
                Step = ConnStep.SelChr;
                // @5330 WaitAndPass(500)：等 0.5 秒让网关完成转交
                // @5348 SelChrWaitTimer.Enabled := TRUE → @2740-2741 到点 SelChrWaitTimer.Enabled:=FALSE; SendQueryChr
                // 换连不重建 socket，所以 CSocketConnect 的 cnsSelChr 分支不会再跑，必须由这个定时器主动发 CM_QUERYCHR。
                _selChrQueryAt = DateTime.UtcNow.AddMilliseconds(1000);
                Diag($"$S {addr}/{port} → cnsSelChr（1s 后发 CM_QUERYCHR）");
            }
            else
            {
                // @5328 CSocket.Active := FALSE（先断开登录网关）
                Close();
                Step = ConnStep.SelChr;
                // @5331-5337 ConnectionStep := cnsSelChr; Address/Port := 选角服; Active := TRUE
                // 连上后 CSocketConnect 的 cnsSelChr 分支会发 CM_QUERYCHR
                Diag($"→ 改连选角服 {addr}:{port}（cnsSelChr）");
                Connect(addr, port);
            }
        }

        /// <summary>台湾 SelChrWaitTimer 的到点时刻（UTC），Pump 里检查。</summary>
        private DateTime _selChrQueryAt = DateTime.MaxValue;

        /// <summary>SM_STARTPLAY 后进入游戏服（台湾 ClientGetStartPlay@5406-5436）。</summary>
        public void SwitchToPlay(string addr, int port)
        {
            if (!BoOneClick)
            {
                Close();
                Step = ConnStep.Play;
                Connect(addr, port);
            }
            else
            {
                lock (_lk) { _soc.Clear(); _buf = string.Empty; }
                SendRaw("$R" + addr + "/" + port + "%");
                Step = ConnStep.Play;
                SendRunLogin();
                Diag($"$R {addr}/{port} → cnsPlay + RunLogin");
            }
        }

        /// <summary>
        /// 协议自检：12 字节头 ↔ 16 字符的编解码往返，以及 ANSI 字符串往返。
        /// 台湾核心约束 DEFBLOCKSIZE=16 = 12 字节 ×8bit ÷6bit。
        /// </summary>
        public static string SelfTest()
        {
            DefaultMessage m = DefaultMessage.Make(MsgId.CM_IDPASSWORD, 0, 0, 0, 0);
            string head = EdCode.EncodeMessage(m);
            DefaultMessage back = EdCode.DecodeMessage(head);

            string probe = "传奇AB";
            string enc = EdCode.EncodeString(probe);
            // 上行用 GBK 编、下行用 Big5 解，两个代码页不同；串往返只能拿发包那一侧自证。
            byte[] raw = Ansi.GetBytes(probe);
            string dec = Ansi.EncodeEncoding.GetString(raw);

            bool ok = head.Length == 16
                      && back.Ident == m.Ident
                      && back.Recog == m.Recog
                      && dec == probe;
            return $"编码 收={Ansi.Encoding.WebName} 发={Ansi.EncodeEncoding.WebName} 头长度={head.Length}(应16) "
                 + $"回读Ident={back.Ident} Recog={back.Recog} "
                 + $"串往返={(dec == probe ? "OK" : "FAIL:" + dec)} 总体={(ok ? "通过" : "失败")}";
        }

        /// <summary>A12：诊断打点。仅 --diag 时落盘，正常游玩静默；错误/断线仍走 Log。</summary>
        private static void Diag(string s)
        {
            if (Game1.DiagEnabled) Log(s);
        }

        private static void Log(string s)
        {
            MirNetLog.Write("[net] " + s);
        }
    }

    /// <summary>
    /// 台湾 <c>Grobal2.pas@605-614</c> 的 TUserEntryInfo（注册/更新账号的必填资料）。
    /// 字段名与顺序逐项对齐，打包时按各字段的 ShortString 上限定宽。
    /// </summary>
    public sealed class UserEntry
    {
        public string LoginId = string.Empty;   // string[10]
        public string Password = string.Empty;  // string[10]
        public string UserName = string.Empty;  // string[20]
        public string SSNo = string.Empty;      // string[14]
        public string Phone = string.Empty;     // string[14]
        public string Quiz = string.Empty;      // string[20]
        public string Answer = string.Empty;    // string[12]
        public string EMail = string.Empty;     // string[40]

        public UserEntry Clone()
        {
            UserEntry c = new UserEntry();
            c.LoginId = LoginId; c.Password = Password; c.UserName = UserName;
            c.SSNo = SSNo; c.Phone = Phone; c.Quiz = Quiz; c.Answer = Answer; c.EMail = EMail;
            return c;
        }
    }

    /// <summary>台湾 <c>Grobal2.pas@615-623</c> 的 TUserEntryAddInfo（补充资料）。</summary>
    public sealed class UserEntryAdd
    {
        public string Quiz2 = string.Empty;        // string[20]
        public string Answer2 = string.Empty;      // string[12]
        public string Birthday = string.Empty;     // string[10]
        public string MobilePhone = string.Empty;  // string[13]
        public string Memo1 = string.Empty;        // string[20]
        public string Memo2 = string.Empty;        // string[20]

        public UserEntryAdd Clone()
        {
            UserEntryAdd c = new UserEntryAdd();
            c.Quiz2 = Quiz2; c.Answer2 = Answer2; c.Birthday = Birthday;
            c.MobilePhone = MobilePhone; c.Memo1 = Memo1; c.Memo2 = Memo2;
            return c;
        }
    }

    /// <summary>
    /// TUserEntryInfo / TUserEntryAddInfo 的 Delphi 内存布局打包。
    /// Delphi 的 ShortString 是「1 字节长度 + N 字节内容」，整个 record 全是 1 字节对齐，
    /// 因此 sizeof 就是各字段 (1+N) 之和：148 / 101 字节，无填充。
    /// </summary>
    public static class UserEntryPack
    {
        /// <summary>sizeof(TUserEntryInfo) = 11+11+21+15+15+21+13+41 = 148</summary>
        public const int INFO_SIZE = 148;
        /// <summary>sizeof(TUserEntryAddInfo) = 21+13+11+14+21+21 = 101</summary>
        public const int ADD_SIZE = 101;

        private static void PutShortString(byte[] buf, ref int pos, int maxChars, string s)
        {
            byte[] b = Ansi.GetBytes(s ?? string.Empty);
            int n = b.Length > maxChars ? maxChars : b.Length;
            buf[pos] = (byte)n;                       // ShortString 的长度字节
            if (n > 0) Array.Copy(b, 0, buf, pos + 1, n);
            pos += 1 + maxChars;                      // 跳过固定宽度（未用部分保持 0）
        }

        public static byte[] PackInfo(UserEntry ue)
        {
            byte[] buf = new byte[INFO_SIZE];
            int pos = 0;
            PutShortString(buf, ref pos, 10, ue.LoginId);
            PutShortString(buf, ref pos, 10, ue.Password);
            PutShortString(buf, ref pos, 20, ue.UserName);
            PutShortString(buf, ref pos, 14, ue.SSNo);
            PutShortString(buf, ref pos, 14, ue.Phone);
            PutShortString(buf, ref pos, 20, ue.Quiz);
            PutShortString(buf, ref pos, 12, ue.Answer);
            PutShortString(buf, ref pos, 40, ue.EMail);
            return buf;
        }

        public static byte[] PackAdd(UserEntryAdd ua)
        {
            byte[] buf = new byte[ADD_SIZE];
            int pos = 0;
            PutShortString(buf, ref pos, 20, ua.Quiz2);
            PutShortString(buf, ref pos, 12, ua.Answer2);
            PutShortString(buf, ref pos, 10, ua.Birthday);
            PutShortString(buf, ref pos, 13, ua.MobilePhone);
            PutShortString(buf, ref pos, 20, ua.Memo1);
            PutShortString(buf, ref pos, 20, ua.Memo2);
            return buf;
        }

        private static string GetShortString(byte[] buf, ref int pos, int maxChars)
        {
            if (pos >= buf.Length) return string.Empty;
            int n = buf[pos];
            if (n > maxChars) n = maxChars;               // 长度字节超出字段宽度时按字段宽度截
            if (pos + 1 + n > buf.Length) n = Math.Max(0, buf.Length - pos - 1);
            // 收侧必须与发侧 PutShortString 的 Ansi.GetBytes（936 上行）同码，
            // 否则账号/密保/邮箱这类用户输入在中台往返一次就变乱码。
            // 服务端 DBServer 的账号库是 GBK，故这里固定 936，不参与「服务端 exe 文案 Big5」那条规则。
            string s = n > 0 ? Ansi.GetStringData(buf, pos + 1, n) : string.Empty;
            pos += 1 + maxChars;
            return s;
        }

        /// <summary>DecodeBuffer(body, @ue, sizeof(TUserEntryInfo)) 的等价实现
        /// （台湾 ClMain.pas@5361 ClientGetNeedUpdateAccount 用它解 SM_NEEDUPDATE_ACCOUNT）。</summary>
        public static UserEntry UnpackInfo(byte[] buf)
        {
            UserEntry ue = new UserEntry();
            if (buf == null || buf.Length < INFO_SIZE) return ue;
            int pos = 0;
            ue.LoginId = GetShortString(buf, ref pos, 10);
            ue.Password = GetShortString(buf, ref pos, 10);
            ue.UserName = GetShortString(buf, ref pos, 20);
            ue.SSNo = GetShortString(buf, ref pos, 14);
            ue.Phone = GetShortString(buf, ref pos, 14);
            ue.Quiz = GetShortString(buf, ref pos, 20);
            ue.Answer = GetShortString(buf, ref pos, 12);
            ue.EMail = GetShortString(buf, ref pos, 40);
            return ue;
        }

        public static UserEntryAdd UnpackAdd(byte[] buf)
        {
            UserEntryAdd ua = new UserEntryAdd();
            if (buf == null || buf.Length < ADD_SIZE) return ua;
            int pos = 0;
            ua.Quiz2 = GetShortString(buf, ref pos, 20);
            ua.Answer2 = GetShortString(buf, ref pos, 12);
            ua.Birthday = GetShortString(buf, ref pos, 10);
            ua.MobilePhone = GetShortString(buf, ref pos, 13);
            ua.Memo1 = GetShortString(buf, ref pos, 20);
            ua.Memo2 = GetShortString(buf, ref pos, 20);
            return ua;
        }
    }

    /// <summary>网络日志走 exe 目录 mirclient.log，便于实机核对。</summary>
    public static class MirNetLog
    {
        public static bool Enabled = true;
        private static readonly object _lk2 = new object();
        public static void Write(string s)
        {
            if (!Enabled) return;
            try
            {
                lock (_lk2)
                {
                    string p = System.IO.Path.Combine(AppContext.BaseDirectory, "mirclient.log");
                    System.IO.File.AppendAllText(p, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }
    }
}
