# Apply only to the pinned disposable engine source tree.
from pathlib import Path
def edit(file,*pairs):
    p=Path(file)
    s=p.read_text(encoding="utf-8-sig")
    for a,b in pairs:
        if s.count(a)!=1: raise ValueError((file,a,s.count(a)))
        s=s.replace(a,b)
    p.write_text('// EZ Sound Lab modification: AAC support.\n'+s,encoding='utf8')
edit('avdtp/include/a2dp_codec.h',('A2DP_SEL_LDAC }','A2DP_SEL_LDAC, A2DP_SEL_AAC }'),('uint8_t allow_ldac;', 'uint8_t allow_ldac, allow_aac;'))
edit('avdtp/include/avdtp_source.h',('#define AVDTP_SRC_SEID_SBC 2','#define AVDTP_SRC_SEID_SBC 2\n#define AVDTP_SRC_SEID_AAC 3'))
# Never advertise more than one optional codec in addition to mandatory SBC.
edit('avdtp/src/avdtp_source.c',('    if (s->prefs.allow_ldac) {','''    if (s->prefs.allow_aac) {
        c = &s->local[s->n_local].caps;
        s->local[s->n_local++].seid = AVDTP_SRC_SEID_AAC;
        memset(c,0,sizeof(*c));
        c->media_transport=1; c->delay_reporting=1; c->has_codec=1;
        c->media_type=AVDTP_MEDIA_AUDIO;
        ez_aac_caps(c);
    } else if (s->prefs.allow_ldac) {'''),
('    if (cfg->codec == A2DP_SEL_LDAC) {','''    if(cfg->codec==A2DP_SEL_AAC) {
        ez_aac_caps(&c);
    } else if (cfg->codec == A2DP_SEL_LDAC) {'''),
('    l = local_sep(s, AVDTP_SRC_SEID_LDAC);','''    l = local_sep(s, AVDTP_SRC_SEID_AAC);
    if(l && !s->ldac_rejected){
        for(i=0;i<s->n_remote;i++){
            if(s->remote[i].caps_valid && ez_aac_match(&s->remote[i].caps,&cfg,0))
                return send_set_configuration(s,&s->remote[i],l->seid,&cfg);
        }
    }
    l = local_sep(s, AVDTP_SRC_SEID_LDAC);'''),
('            if (s->config.codec == A2DP_SEL_LDAC) {','            if (s->config.codec==A2DP_SEL_AAC || s->config.codec == A2DP_SEL_LDAC) {'),
('    if (caps.codec_type == A2DP_CODEC_VENDOR) {','''    if(caps.codec_type==2) {
        err=ez_aac_match(&caps,&cfg,1)?0:A2DP_ERR_NOT_SUPPORTED_CODEC_TYPE;
    } else if (caps.codec_type == A2DP_CODEC_VENDOR) {'''),
('        if (s->config.codec == A2DP_SEL_LDAC) {','''        if(s->config.codec==A2DP_SEL_AAC) {
            ez_aac_caps(&c);
        } else if (s->config.codec == A2DP_SEL_LDAC) {'''),
('#include "avdtp_source.h"','''#include "avdtp_source.h"
#include <string.h>
static const uint8_t ez_aac[6]={0x40,0,0x84,0x02,0x71,0};
static void ez_aac_caps(avdtp_caps *c) {
    c->codec_type=2;c->codec_info_len=6;
    memcpy(c->codec_info,ez_aac,6);
}
static int ez_aac_match(const avdtp_caps *c,a2dp_config *cfg,int strict) {
    const uint8_t *p=c->codec_info;
    uint32_t rate;
    if(!c->has_codec || c->media_type!=AVDTP_MEDIA_AUDIO || c->codec_type!=2 ||
       c->codec_info_len!=6 || !(p[0]&0x40) || (p[2]&0x84)!=0x84)return 0;
    rate=((uint32_t)(p[3]&127)<<16)|((uint32_t)p[4]<<8)|p[5];
    if(rate && rate<160000)return 0;
    if(strict && memcmp(p,ez_aac,6)!=0)return 0;
    memset(cfg,0,sizeof(*cfg));
    cfg->codec=A2DP_SEL_AAC;cfg->channels=2;cfg->sample_rate=48000;
    return 1;
}'''))
edit('driver/LdacA2dp/public.h',('UINT8 LdacChannelModeMask;\n    UINT8 Reserved;', 'UINT8 LdacChannelModeMask;\n    UINT8 AllowAac;'),('LdacA2dpCodecLdac = 2,','LdacA2dpCodecLdac = 2, LdacA2dpCodecAac = 3,'))
edit('driver/LdacA2dp/ioctl.c',('out->allow_ldac =','out->allow_aac = in->AllowAac != 0;\n    out->allow_ldac ='),('Out->Codec = cfg->codec','Out->Codec = cfg->codec==A2DP_SEL_AAC ? LdacA2dpCodecAac : cfg->codec'))
edit('service/svc.h',('bool ldac = true;','bool aac=false;\n    bool ldac = true;'),('virtual ~AudioEncoder() = default;', 'virtual ~AudioEncoder() = default;\n    virtual bool Failed() const {return false;}'),('std::unique_ptr<AudioEncoder> MakeSbcEncoder();','std::unique_ptr<AudioEncoder> MakeSbcEncoder();\nstd::unique_ptr<AudioEncoder> MakeAacEncoder();'))
edit('service/settings.cpp',('out.ldac = Text(*dev, "codec", "LDAC") != "SBC";','out.aac=Text(*dev,"codec","LDAC")=="AAC";\n    out.ldac = Text(*dev, "codec", "LDAC") == "LDAC";'),('p.allow_ldac = s.ldac;','p.allow_aac=s.aac; p.allow_ldac = s.ldac;'),('return a.ldac == b.ldac','return a.aac==b.aac && a.ldac == b.ldac'),('    if (link.codec != "LDAC")','    if(link.codec=="AAC")return prefs.allow_aac!=0;\n    if (link.codec != "LDAC")'),('    if (link.codec == "SBC")','    if(link.codec=="AAC")return "Stereo";\n    if (link.codec == "SBC")'))
edit('service/sinks.cpp',('p.AllowLdac = prefs.allow_ldac;', 'p.AllowAac=prefs.allow_aac; p.AllowLdac = prefs.allow_ldac;'),('link.codec = st.Codec == LdacA2dpCodecLdac','link.codec = st.Codec==LdacA2dpCodecAac ? "AAC" : st.Codec == LdacA2dpCodecLdac'),('if (prefs.allow_ldac && a2dp_select_ldac','if(prefs.allow_aac){ link.codec="AAC";cfg={};cfg.sample_rate=48000;cfg.channels=2;link.ldacCm=LDAC_CM_STEREO; } else if (prefs.allow_ldac && a2dp_select_ldac'))
edit('service/session.cpp',('if (info.codec != "SBC" && info.codec != "LDAC")','if (info.codec!="AAC" && info.codec != "SBC" && info.codec != "LDAC")'),('enc = info.codec == "SBC"', 'enc = info.codec=="AAC"?MakeAacEncoder():info.codec == "SBC"'),('enc->Encode(frames, count, packets);','''enc->Encode(frames, count, packets);
            if(enc->Failed()){err="AAC encode failed";end=SessionEnd::Error;break;}'''),('if (dump && p.size() > 13)','''if(dump && info.codec=="AAC" && p.size()>12) {
                    // Frame the RTP datagrams for offline inspection. Never written without --dump.
                    fputc((int)(p.size()>>8),dump);fputc((int)p.size()&255,dump);
                    fwrite(p.data(),1,p.size(),dump);
                } else if (dump && p.size() > 13)'''))
with open('CMakeLists.txt','a') as f:
    f.write("""
target_include_directories(ldacsvc_core PRIVATE mf/core/include mf/codecs/include)
target_sources(ldacsvc_core PRIVATE EzAac.cpp mf/codecs/src/enc_aac_mf.cpp mf/core/src/media.c mf/core/src/a2dp_codecs.c)
target_compile_definitions(ldacsvc_core PRIVATE OA2DP_WITH_MFAAC)
target_link_libraries(ldacsvc_core PUBLIC mfplat mfuuid)
""")
edit('avdtp/tests/sim_sink.h',('uint8_t reject_ldac;', 'uint8_t ez_aac; uint8_t reject_ldac;'))
edit('avdtp/tests/sim_sink.c',('memcpy(c->codec_info, aac, sizeof(aac));','memcpy(c->codec_info, aac, sizeof(aac)); if(k->ez_aac)c->codec_info[0]=0x40;'),('(seid == SIM_SEID_LDAC && k->reject_ldac)', '(seid==SIM_SEID_AAC && k->ez_aac==2) || (seid == SIM_SEID_LDAC && k->reject_ldac)'),('k->configured_seid = seid;', '''if(seid==SIM_SEID_AAC) {
            static const uint8_t expect[]={0x40,0,0x84,2,0x71,0};
            if(want.codec_type!=2 || want.codec_info_len!=6 || memcmp(want.codec_info,expect,6))return;
        }
        k->configured_seid = seid;'''))
edit('avdtp/tests/test_loopback.c',('    test_ldac_happy_path();','''    for(int mode=0;mode<3;mode++) {
        harness h;
        a2dp_prefs p;
        a2dp_prefs_default(&p);p.allow_ldac=0;p.allow_aac=1;
        setup(&h,&p); h.sink.ez_aac=(uint8_t)mode;
        CHECK_EQ(avdtp_src_connect(&h.src),0);
        pump(&h);
        CHECK_EQ(h.src.state,AVDTP_SRC_STREAMING);
        CHECK_EQ(h.src.config.codec,mode==1?A2DP_SEL_AAC:A2DP_SEL_SBC);
        CHECK_EQ(h.src.remote_seid,mode==1?SIM_SEID_AAC:SIM_SEID_SBC);
        CHECK(h.sink.streaming);
    }
    test_ldac_happy_path();'''))
# Isolate the IOCTL ABI and load the selected device's preferences even
# when the service starts without an explicit address.
edit('driver/LdacA2dp/public.h',('365d7148-308e-4162','ac5725d8-3f77-4b1b'),('0x365d7148, 0x308e, 0x4162','0xac5725d8, 0x3f77, 0x4b1b'))
edit('service/sinks.cpp',('int DriverLinkState(uint64_t address)', '''uint64_t EzDeviceAddress()
{
    DriverSink probe(0);
    LDACA2DP_STATUS st{};
    return probe.Probe(st)?st.RemoteAddress:0;
}

int DriverLinkState(uint64_t address)'''))
edit('service/session.cpp',('    // settings -> preferences','''    if(!addr && o.sinkKind=="driver"){
        extern uint64_t EzDeviceAddress();
        addr=EzDeviceAddress();
        if(!addr)return err="No EZ Sound driver endpoint",SessionEnd::Error;
        address=FormatAddress(addr);
    }
    // settings -> preferences'''),('    if (!makeEncoder(enc))\n        return SessionEnd::Error;', '''    if (!makeEncoder(enc)){
        if(info.codec!="AAC" || o.sinkKind!="driver")return SessionEnd::Error;
        fprintf(stderr,"AAC init failed, requesting SBC instead.\\n");
        sink->Disconnect();
        prefs.allow_ldac=prefs.allow_aac=0;
        sink=MakeDriverSink(addr);
        info=LinkInfo{};
        err.clear();
        if(!sink->Open(prefs,info,err) || info.codec!="SBC" || !makeEncoder(enc))
            return SessionEnd::Error;
    }'''))
