// EZ Sound Lab. AAC-LC stereo, 48 kHz at 160 kbit/s.
// The Media Foundation transform and LATM/RTP writers come from OpenA2DP (MIT).
#include "service/svc.h"
#include <algorithm>
#include <cmath>
#include <array>
#include "oa2dp/encoder.h"
#include "oa2dp/media.h"

extern "C" int oa2dp_aac_mf_encoder_create(const oa2dp_codec_caps*,const oa2dp_settings*,oa2dp_encoder**);
extern "C" void oa2dp_pcm_to_s16(const int32_t* in,int16_t* out,size_t n) {
    for(size_t i=0;i<n;++i)out[i]=static_cast<int16_t>(std::clamp((in[i]+128)>>8,-32768,32767));
}

class EzAac final : public AudioEncoder {
    oa2dp_encoder* enc=nullptr;
    oa2dp_rtp rtp{};
    std::array<int32_t,2048> samples{};
    std::array<uint8_t,8192> output{},packet{};
    size_t used=0;
    bool failed=false;
public:
    ~EzAac() override { if(enc)enc->ops->destroy(enc); }
    bool Init(const LinkInfo& link,const DeviceSettings&,std::string& err) override {
        if(link.sampleRate!=48000 || link.channels!=2 || link.mtu<64) {
            err="Invalid AAC configuration";return false;
        }
        oa2dp_codec_caps cfg{};
        cfg.codec=OA2DP_CODEC_AAC;
        cfg.u.aac.object_type=OA2DP_AAC_OBJ_MPEG4_LC;
        cfg.u.aac.freq=OA2DP_AAC_FREQ_48000;
        cfg.u.aac.channels=OA2DP_AAC_CH_2;
        cfg.u.aac.bitrate=160000;
        if(oa2dp_rtp_init(&rtp,OA2DP_CODEC_AAC,packet.data(),std::min<size_t>(link.mtu,packet.size()),0x455A0001)<0 ||
            oa2dp_aac_mf_encoder_create(&cfg,nullptr,&enc)!=OA2DP_OK) {
            err="AAC transform unavailable";return false;
        }
        return true;
    }
    void Encode(const float* pcm,size_t frames,std::vector<std::vector<uint8_t>>& packets) override {
        for(size_t i=0;i<frames*2;++i){
            float v=std::isfinite(pcm[i])?std::clamp(pcm[i],-1.f,1.f):0.f;
            samples[used++]=static_cast<int32_t>(v*8388607.f);
            if(used!=samples.size())continue;
            used=0;
            size_t bytes=0;
            uint8_t count=0;
            if(enc->ops->encode(enc,samples.data(),output.data(),output.size(),&bytes,&count)!=OA2DP_OK ||
                bytes>output.size() || count>1) {failed=true;return;}
            if(!count)continue;
            size_t offset=0;
            while(offset<bytes){
                int n=oa2dp_rtp_fragment(&rtp,output.data(),bytes,1024,&offset);
                if(n<=12){failed=true;return;}
                packets.emplace_back(packet.begin(),packet.begin()+n);
            }
        }
    }
    bool Failed() const override {return failed;}
    std::string Describe() const override { return "Windows Media Foundation AAC-LC / LATM"; }
    std::string Quality() const override {return "LC";}
    int NominalKbps() const override {return 160;}
    int BitDepth() const override {return 16;}
};
std::unique_ptr<AudioEncoder> MakeAacEncoder(){return std::make_unique<EzAac>();}
