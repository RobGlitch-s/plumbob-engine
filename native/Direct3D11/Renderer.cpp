#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <d3d10.h>
#include <d3dcompiler.h>
#include <wrl/client.h>
#include <SDL3/SDL_gpu.h>
#include <memory>
#include <algorithm>
#include <cstring>

static_assert(sizeof(SDL_GPUGraphicsPipelineCreateInfo) == 168);
static_assert(sizeof(SDL_GPUColorTargetInfo) == 64);
static_assert(sizeof(SDL_GPUDepthStencilTargetInfo) == 32);
static_assert(sizeof(SDL_GPUBlitInfo) == 96);
static_assert(SDL_GPU_COMPAREOP_GREATER_OR_EQUAL == static_cast<int>(D3D11_COMPARISON_GREATER_EQUAL));

using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)

static bool check(HRESULT hr, const char* operation)
{
    return SUCCEEDED(hr) || SDL_SetError("Direct3D 11 %s failed (0x%08lx)", operation, hr);
}

struct SDL_GPUTexture
{
    ComPtr<ID3D11Texture2D> data;
    ComPtr<ID3D11ShaderResourceView> input;
    ComPtr<ID3D11RenderTargetView> color;
    ComPtr<ID3D11DepthStencilView> depth;
    DXGI_FORMAT format{};
    UINT width{}, height{}, samples{1};
    UINT bytes() const
    {
        return format == DXGI_FORMAT_R8_UNORM ? 1 : format == DXGI_FORMAT_R16G16B16A16_FLOAT ? 8 : 4;
    }
};

struct SDL_GPUBuffer
{
    ComPtr<ID3D11Buffer> data;
    ComPtr<ID3D11ShaderResourceView> input;
};

struct SDL_GPUTransferBuffer
{
    std::unique_ptr<BYTE[]> data;
    ComPtr<ID3D11Texture2D> staging;
    UINT size{}, pitch{}, rows{}, offset{}, rowBytes{};
};

struct SDL_GPUShader
{
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps;
};

struct SDL_GPUGraphicsPipeline : SDL_GPUShader
{
    ComPtr<ID3D11RasterizerState> raster;
    ComPtr<ID3D11BlendState> blend;
    ComPtr<ID3D11DepthStencilState> depth;
    D3D11_PRIMITIVE_TOPOLOGY topology{};
};

struct Device
{
    ComPtr<ID3D11Device> gpu;
    ComPtr<ID3D11DeviceContext> ctx;
    ComPtr<IDXGISwapChain> swap;
    SDL_GPUTexture screen;
    HWND hwnd{};
    UINT interval{1};
    ComPtr<ID3D11Buffer> uniforms[2][D3D11_COMMONSHADER_CONSTANT_BUFFER_API_SLOT_COUNT];
    UINT capacity[2][D3D11_COMMONSHADER_CONSTANT_BUFFER_API_SLOT_COUNT]{};
    SDL_GPUGraphicsPipeline scale;
    ComPtr<ID3D11SamplerState> filter[2];
};

struct Command
{
    Device* device;
    bool present{}, failed{};
    ComPtr<ID3D11Texture2D> resolveSource, resolveTarget;
    DXGI_FORMAT resolveFormat{};
};

static DXGI_FORMAT formatOf(SDL_GPUTextureFormat format)
{
    switch (format)
    {
        case SDL_GPU_TEXTUREFORMAT_R8_UNORM: return DXGI_FORMAT_R8_UNORM;
        case SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM: return DXGI_FORMAT_R8G8B8A8_UNORM;
        case SDL_GPU_TEXTUREFORMAT_R8G8B8A8_UNORM_SRGB: return DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
        case SDL_GPU_TEXTUREFORMAT_D32_FLOAT: return DXGI_FORMAT_D32_FLOAT;
        case SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT: return DXGI_FORMAT_R16G16B16A16_FLOAT;
        case SDL_GPU_TEXTUREFORMAT_R32_FLOAT: return DXGI_FORMAT_R32_FLOAT;
        default: return DXGI_FORMAT_UNKNOWN;
    }
}

API Device* CreateGPUDevice()
{
    auto d = std::make_unique<Device>();
    D3D_FEATURE_LEVEL level = D3D_FEATURE_LEVEL_11_0;
    if (!check(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, &level, 1,
        D3D11_SDK_VERSION, &d->gpu, nullptr, &d->ctx), "create device (feature level 11_0)")) return nullptr;
    ComPtr<ID3D10Multithread> threading;
    if (SUCCEEDED(d->ctx.As(&threading))) threading->SetMultithreadProtected(TRUE);
    return d.release();
}

API void DestroyGPUDevice(Device* d)
{
    d->ctx->ClearState();
    d->ctx->Flush();
    delete d;
}

API bool GPUTextureSupportsSampleCount(Device* d, SDL_GPUTextureFormat format, UINT samples)
{
    UINT quality = 0;
    return SUCCEEDED(d->gpu->CheckMultisampleQualityLevels(formatOf(format), 1u << samples, &quality)) && quality;
}

API bool ClaimWindowForGPUDevice(Device* d, SDL_Window* window)
{
    d->hwnd = static_cast<HWND>(SDL_GetPointerProperty(SDL_GetWindowProperties(window), SDL_PROP_WINDOW_WIN32_HWND_POINTER, nullptr));
    if (!d->hwnd) return SDL_SetError("Direct3D 11 requires a Win32 window");
    ComPtr<IDXGIDevice> dxgi;
    ComPtr<IDXGIAdapter> adapter;
    ComPtr<IDXGIFactory> factory;
    if (!check(d->gpu.As(&dxgi), "query DXGI") ||
        !check(dxgi->GetAdapter(&adapter), "get adapter") ||
        !check(adapter->GetParent(IID_PPV_ARGS(&factory)), "get factory")) return false;
    DXGI_SWAP_CHAIN_DESC desc{};
    desc.BufferCount = 2;
    desc.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    desc.OutputWindow = d->hwnd;
    desc.SampleDesc.Count = 1;
    desc.Windowed = TRUE;
    desc.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;
    if (!check(factory->CreateSwapChain(d->gpu.Get(), &desc, &d->swap), "create swap chain")) return false;
    factory->MakeWindowAssociation(d->hwnd, DXGI_MWA_NO_ALT_ENTER);
    return true;
}

API void ReleaseWindowFromGPUDevice(Device* d, SDL_Window*)
{
    d->ctx->OMSetRenderTargets(0, nullptr, nullptr);
    d->screen = {};
    d->swap.Reset();
    d->hwnd = nullptr;
}

API bool WindowSupportsGPUSwapchainComposition(Device*, SDL_Window*, int composition)
{
    return composition == SDL_GPU_SWAPCHAINCOMPOSITION_SDR_LINEAR;
}

API bool SetGPUSwapchainParameters(Device* d, SDL_Window* window, int composition, int mode)
{
    if (!WindowSupportsGPUSwapchainComposition(d, window, composition)) return false;
    d->interval = mode == SDL_GPU_PRESENTMODE_IMMEDIATE ? 0 : 1;
    return true;
}

API bool WaitAndAcquireGPUSwapchainTexture(Command* cmd, SDL_Window*, SDL_GPUTexture** output, UINT* width, UINT* height)
{
    auto d = cmd->device;
    *output = nullptr;
    *width = *height = 0;
    RECT rect{};
    if (!GetClientRect(d->hwnd, &rect)) return SDL_SetError("Cannot read Direct3D 11 window size");
    if (IsIconic(d->hwnd) || !rect.right || !rect.bottom) return true;
    *width = rect.right;
    *height = rect.bottom;
    auto& screen = d->screen;
    if (!screen.data || screen.width != *width || screen.height != *height)
    {
        d->ctx->OMSetRenderTargets(0, nullptr, nullptr);
        screen = {};
        if (!check(d->swap->ResizeBuffers(0, *width, *height, DXGI_FORMAT_UNKNOWN, 0), "resize") ||
            !check(d->swap->GetBuffer(0, IID_PPV_ARGS(&screen.data)), "get back buffer")) return false;
        screen.width = *width;
        screen.height = *height;
        screen.format = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
        D3D11_RENDER_TARGET_VIEW_DESC view{};
        view.Format = screen.format;
        view.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2D;
        if (!check(d->gpu->CreateRenderTargetView(screen.data.Get(), &view, &screen.color), "back buffer view")) return false;
    }
    cmd->present = true;
    *output = &screen;
    return true;
}

API ID3D11SamplerState* CreateGPUSampler(Device* d, const SDL_GPUSamplerCreateInfo* info)
{
    D3D11_SAMPLER_DESC desc{};
    desc.AddressU = desc.AddressV = desc.AddressW = info->address_mode_u == SDL_GPU_SAMPLERADDRESSMODE_REPEAT
        ? D3D11_TEXTURE_ADDRESS_WRAP : D3D11_TEXTURE_ADDRESS_CLAMP;
    desc.Filter = info->enable_anisotropy ? D3D11_FILTER_ANISOTROPIC :
        info->min_filter == SDL_GPU_FILTER_NEAREST ? D3D11_FILTER_MIN_MAG_MIP_POINT :
        info->mipmap_mode == SDL_GPU_SAMPLERMIPMAPMODE_LINEAR ? D3D11_FILTER_MIN_MAG_MIP_LINEAR : D3D11_FILTER_MIN_MAG_LINEAR_MIP_POINT;
    desc.MaxAnisotropy = std::max(1u, static_cast<UINT>(info->max_anisotropy));
    desc.MaxLOD = info->max_lod;
    desc.ComparisonFunc = D3D11_COMPARISON_ALWAYS;
    ID3D11SamplerState* result = nullptr;
    check(d->gpu->CreateSamplerState(&desc, &result), "sampler");
    return result;
}

API void ReleaseGPUSampler(Device*, ID3D11SamplerState* sampler) { sampler->Release(); }

API SDL_GPUShader* CreateGPUShader(Device* d, const SDL_GPUShaderCreateInfo* info)
{
    auto shader = std::make_unique<SDL_GPUShader>();
    HRESULT hr = info->stage == SDL_GPU_SHADERSTAGE_VERTEX
        ? d->gpu->CreateVertexShader(info->code, info->code_size, nullptr, &shader->vs)
        : d->gpu->CreatePixelShader(info->code, info->code_size, nullptr, &shader->ps);
    return check(hr, "shader") ? shader.release() : nullptr;
}

API void ReleaseGPUShader(Device*, SDL_GPUShader* shader) { delete shader; }

static D3D11_BLEND factor(SDL_GPUBlendFactor f)
{
    switch (f)
    {
        case SDL_GPU_BLENDFACTOR_ONE: return D3D11_BLEND_ONE;
        case SDL_GPU_BLENDFACTOR_SRC_COLOR: return D3D11_BLEND_SRC_COLOR;
        case SDL_GPU_BLENDFACTOR_DST_COLOR: return D3D11_BLEND_DEST_COLOR;
        case SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA: return D3D11_BLEND_INV_SRC_ALPHA;
        default: return D3D11_BLEND_ZERO;
    }
}

API SDL_GPUGraphicsPipeline* CreateGPUGraphicsPipeline(Device* d, const SDL_GPUGraphicsPipelineCreateInfo* info)
{
    auto p = std::make_unique<SDL_GPUGraphicsPipeline>();
    p->vs = info->vertex_shader->vs;
    p->ps = info->fragment_shader->ps;
    p->topology = info->primitive_type == SDL_GPU_PRIMITIVETYPE_POINTLIST ?
        D3D11_PRIMITIVE_TOPOLOGY_POINTLIST : D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST;
    D3D11_RASTERIZER_DESC raster{};
    raster.FillMode = D3D11_FILL_SOLID;
    raster.CullMode = D3D11_CULL_NONE;
    raster.ScissorEnable = TRUE;
    raster.MultisampleEnable = info->multisample_state.sample_count != SDL_GPU_SAMPLECOUNT_1;
    raster.DepthClipEnable = info->rasterizer_state.enable_depth_clip;
    D3D11_DEPTH_STENCIL_DESC depth{};
    auto& ds = info->depth_stencil_state;
    depth.DepthEnable = ds.enable_depth_test;
    depth.DepthWriteMask = ds.enable_depth_write ? D3D11_DEPTH_WRITE_MASK_ALL : D3D11_DEPTH_WRITE_MASK_ZERO;
    depth.DepthFunc = ds.enable_depth_test ? static_cast<D3D11_COMPARISON_FUNC>(ds.compare_op) : D3D11_COMPARISON_ALWAYS;
    D3D11_BLEND_DESC blend{};
    blend.IndependentBlendEnable = info->target_info.num_color_targets > 1;
    for (UINT i = 0; i < info->target_info.num_color_targets; ++i)
    {
        auto& b = info->target_info.color_target_descriptions[i].blend_state;
        auto& rt = blend.RenderTarget[i];
        rt.RenderTargetWriteMask = b.enable_color_write_mask ? b.color_write_mask : D3D11_COLOR_WRITE_ENABLE_ALL;
        rt.BlendEnable = b.enable_blend;
        rt.SrcBlend = factor(b.src_color_blendfactor);
        rt.DestBlend = factor(b.dst_color_blendfactor);
        rt.SrcBlendAlpha = factor(b.src_alpha_blendfactor);
        rt.DestBlendAlpha = factor(b.dst_alpha_blendfactor);
        rt.BlendOp = rt.BlendOpAlpha = D3D11_BLEND_OP_ADD;
    }
    if (!check(d->gpu->CreateRasterizerState(&raster, &p->raster), "rasterizer") ||
        !check(d->gpu->CreateDepthStencilState(&depth, &p->depth), "depth state") ||
        !check(d->gpu->CreateBlendState(&blend, &p->blend), "blend state")) return nullptr;
    return p.release();
}

API void ReleaseGPUGraphicsPipeline(Device*, SDL_GPUGraphicsPipeline* p) { delete p; }

API SDL_GPUTexture* CreateGPUTexture(Device* d, const SDL_GPUTextureCreateInfo* info)
{
    auto t = std::make_unique<SDL_GPUTexture>();
    t->format = formatOf(info->format);
    D3D11_TEXTURE2D_DESC desc{};
    desc.Width = t->width = info->width;
    desc.Height = t->height = info->height;
    desc.SampleDesc.Count = t->samples = 1u << info->sample_count;
    desc.ArraySize = 1;
    desc.MipLevels = info->num_levels;
    const bool depth = t->format == DXGI_FORMAT_D32_FLOAT;
    desc.Format = depth ? DXGI_FORMAT_R32_TYPELESS : t->format;
    if (info->usage & SDL_GPU_TEXTUREUSAGE_SAMPLER) desc.BindFlags |= D3D11_BIND_SHADER_RESOURCE;
    if (info->usage & SDL_GPU_TEXTUREUSAGE_COLOR_TARGET) desc.BindFlags |= D3D11_BIND_RENDER_TARGET;
    if (info->usage & SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET) desc.BindFlags |= D3D11_BIND_DEPTH_STENCIL;
    if (!check(d->gpu->CreateTexture2D(&desc, nullptr, &t->data), "texture")) return nullptr;
    if (desc.BindFlags & D3D11_BIND_SHADER_RESOURCE)
    {
        D3D11_SHADER_RESOURCE_VIEW_DESC view{};
        view.Format = depth ? DXGI_FORMAT_R32_FLOAT : desc.Format;
        view.ViewDimension = t->samples == 1 ? D3D11_SRV_DIMENSION_TEXTURE2D : D3D11_SRV_DIMENSION_TEXTURE2DMS;
        view.Texture2D.MipLevels = desc.MipLevels;
        if (!check(d->gpu->CreateShaderResourceView(t->data.Get(), &view, &t->input), "texture view")) return nullptr;
    }
    if (desc.BindFlags & D3D11_BIND_RENDER_TARGET)
    {
        if (!check(d->gpu->CreateRenderTargetView(t->data.Get(), nullptr, &t->color), "render target")) return nullptr;
    }
    if (desc.BindFlags & D3D11_BIND_DEPTH_STENCIL)
    {
        D3D11_DEPTH_STENCIL_VIEW_DESC view{};
        view.Format = t->format;
        view.ViewDimension = t->samples == 1 ? D3D11_DSV_DIMENSION_TEXTURE2D : D3D11_DSV_DIMENSION_TEXTURE2DMS;
        if (!check(d->gpu->CreateDepthStencilView(t->data.Get(), &view, &t->depth), "depth view")) return nullptr;
    }
    return t.release();
}

API void ReleaseGPUTexture(Device*, SDL_GPUTexture* t) { delete t; }

API SDL_GPUBuffer* CreateGPUBuffer(Device* d, const SDL_GPUBufferCreateInfo* info)
{
    auto b = std::make_unique<SDL_GPUBuffer>();
    D3D11_BUFFER_DESC desc{};
    desc.ByteWidth = (info->size + 3u) & ~3u;
    desc.BindFlags = D3D11_BIND_SHADER_RESOURCE;
    desc.MiscFlags = D3D11_RESOURCE_MISC_BUFFER_ALLOW_RAW_VIEWS;
    D3D11_SHADER_RESOURCE_VIEW_DESC view{};
    view.Format = DXGI_FORMAT_R32_TYPELESS;
    view.ViewDimension = D3D11_SRV_DIMENSION_BUFFEREX;
    view.BufferEx.NumElements = desc.ByteWidth / 4;
    view.BufferEx.Flags = D3D11_BUFFEREX_SRV_FLAG_RAW;
    if (!check(d->gpu->CreateBuffer(&desc, nullptr, &b->data), "storage buffer") ||
        !check(d->gpu->CreateShaderResourceView(b->data.Get(), &view, &b->input), "storage buffer view")) return nullptr;
    return b.release();
}

API void ReleaseGPUBuffer(Device*, SDL_GPUBuffer* b) { delete b; }

API SDL_GPUTransferBuffer* CreateGPUTransferBuffer(Device*, const SDL_GPUTransferBufferCreateInfo* info)
{
    auto b = std::make_unique<SDL_GPUTransferBuffer>();
    b->size = info->size;
    b->data.reset(new(std::nothrow) BYTE[b->size]);
    if (!b->data) { SDL_SetError("Direct3D 11 transfer buffer allocation failed"); return nullptr; }
    return b.release();
}

API void ReleaseGPUTransferBuffer(Device*, SDL_GPUTransferBuffer* b) { delete b; }

API BYTE* MapGPUTransferBuffer(Device* d, SDL_GPUTransferBuffer* b, bool)
{
    if (b->staging && b->rows)
    {
        D3D11_MAPPED_SUBRESOURCE mapped{};
        if (!check(d->ctx->Map(b->staging.Get(), 0, D3D11_MAP_READ, 0, &mapped), "read pixels")) return nullptr;
        for (UINT y = 0; y < b->rows; ++y)
            std::memcpy(b->data.get() + b->offset + y * b->pitch,
                static_cast<BYTE*>(mapped.pData) + y * mapped.RowPitch, b->rowBytes);
        d->ctx->Unmap(b->staging.Get(), 0);
        b->rows = 0;
    }
    return b->data.get();
}

API void UnmapGPUTransferBuffer(Device*, SDL_GPUTransferBuffer*) {}

API Command* AcquireGPUCommandBuffer(Device* d) { return new Command{d}; }
API Command* BeginGPUCopyPass(Command* cmd) { return cmd; }
API void EndGPUCopyPass(Command*) {}

API void UploadToGPUTexture(Command* cmd, const SDL_GPUTextureTransferInfo* src, const SDL_GPUTextureRegion* dst, bool)
{
    D3D11_BOX box{dst->x, dst->y, 0, dst->x + dst->w, dst->y + dst->h, 1};
    UINT pitch = (src->pixels_per_row ? src->pixels_per_row : dst->w) * dst->texture->bytes();
    if (!dst->h || src->offset + UINT64(dst->h - 1) * pitch + UINT64(dst->w) * dst->texture->bytes() > src->transfer_buffer->size)
    {
        cmd->failed = true;
        SDL_SetError("Direct3D 11 texture upload exceeds transfer buffer");
        return;
    }
    cmd->device->ctx->UpdateSubresource(dst->texture->data.Get(), dst->mip_level, &box,
        src->transfer_buffer->data.get() + src->offset, pitch, 0);
}

API void UploadToGPUBuffer(Command* cmd, const SDL_GPUTransferBufferLocation* src, const SDL_GPUBufferRegion* dst, bool)
{
    if (UINT64(src->offset) + dst->size > src->transfer_buffer->size)
    {
        cmd->failed = true;
        SDL_SetError("Direct3D 11 upload exceeds transfer buffer");
        return;
    }
    D3D11_BOX box{dst->offset, 0, 0, dst->offset + dst->size, 1, 1};
    cmd->device->ctx->UpdateSubresource(dst->buffer->data.Get(), 0, &box,
        src->transfer_buffer->data.get() + src->offset, 0, 0);
}

API void CopyGPUTextureToTexture(Command* cmd, const SDL_GPUTextureLocation* src,
    const SDL_GPUTextureLocation* dst, UINT w, UINT h, UINT, bool)
{
    auto t = src->texture;
    D3D11_BOX box{src->x, src->y, 0, src->x + w, src->y + h, 1};
    const bool whole = t->depth || t->samples > 1;
    cmd->device->ctx->CopySubresourceRegion(dst->texture->data.Get(), dst->mip_level, dst->x, dst->y, 0,
        t->data.Get(), src->mip_level, whole ? nullptr : &box);
}

API void DownloadFromGPUTexture(Command* cmd, const SDL_GPUTextureRegion* src, const SDL_GPUTextureTransferInfo* dst)
{
    auto b = dst->transfer_buffer;
    auto t = src->texture;
    auto d = cmd->device;
    b->rowBytes = src->w * t->bytes();
    b->offset = dst->offset;
    b->pitch = dst->pixels_per_row ? dst->pixels_per_row * t->bytes() : b->rowBytes;
    if (!src->h || b->offset + UINT64(src->h - 1) * b->pitch + b->rowBytes > b->size)
    {
        cmd->failed = true;
        SDL_SetError("Direct3D 11 readback exceeds transfer buffer");
        return;
    }
    D3D11_TEXTURE2D_DESC desc{};
    if (b->staging) b->staging->GetDesc(&desc);
    DXGI_FORMAT format = t->depth ? DXGI_FORMAT_R32_TYPELESS : t->format;
    if (desc.Width != src->w || desc.Height != src->h || desc.Format != format)
    {
        desc.Width = src->w;
        desc.Height = src->h;
        desc.Format = format;
        desc.ArraySize = desc.MipLevels = desc.SampleDesc.Count = 1;
        desc.Usage = D3D11_USAGE_STAGING;
        desc.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
        if (!check(d->gpu->CreateTexture2D(&desc, nullptr, b->staging.ReleaseAndGetAddressOf()), "readback texture"))
        {
            cmd->failed = true;
            return;
        }
    }
    b->rows = src->h;
    D3D11_BOX box{src->x, src->y, 0, src->x + src->w, src->y + src->h, 1};
    d->ctx->CopySubresourceRegion(b->staging.Get(), 0, 0, 0, 0, t->data.Get(), src->mip_level, t->depth ? nullptr : &box);
}

API void SetGPUScissor(Command* cmd, const SDL_Rect* s)
{
    D3D11_RECT rect{s->x, s->y, s->x + s->w, s->y + s->h};
    cmd->device->ctx->RSSetScissorRects(1, &rect);
}

API void SetGPUViewport(Command* cmd, const SDL_GPUViewport* v)
{
    D3D11_VIEWPORT viewport{v->x, v->y, v->w, v->h, v->min_depth, v->max_depth};
    cmd->device->ctx->RSSetViewports(1, &viewport);
}

API Command* BeginGPURenderPass(Command* cmd, const SDL_GPUColorTargetInfo* targets, UINT count,
    const SDL_GPUDepthStencilTargetInfo* depth)
{
    auto ctx = cmd->device->ctx.Get();
    ID3D11RenderTargetView* colors[D3D11_SIMULTANEOUS_RENDER_TARGET_COUNT]{};
    auto surface = count ? targets[0].texture : depth->texture;
    for (UINT i = 0; i < count; ++i)
    {
        auto& target = targets[i];
        colors[i] = target.texture->color.Get();
        if (target.load_op == SDL_GPU_LOADOP_CLEAR) ctx->ClearRenderTargetView(colors[i], &target.clear_color.r);
        if (target.store_op == SDL_GPU_STOREOP_RESOLVE)
        {
            cmd->resolveSource = target.texture->data;
            cmd->resolveTarget = target.resolve_texture->data;
            cmd->resolveFormat = target.texture->format;
        }
    }
    auto ds = depth ? depth->texture->depth.Get() : nullptr;
    if (ds && depth->load_op == SDL_GPU_LOADOP_CLEAR) ctx->ClearDepthStencilView(ds, D3D11_CLEAR_DEPTH, depth->clear_depth, 0);
    ctx->OMSetRenderTargets(count, colors, ds);
    D3D11_VIEWPORT viewport{0, 0, float(surface->width), float(surface->height), 0, 1};
    D3D11_RECT rect{0, 0, LONG(surface->width), LONG(surface->height)};
    ctx->RSSetViewports(1, &viewport);
    ctx->RSSetScissorRects(1, &rect);
    return cmd;
}

API void EndGPURenderPass(Command* cmd)
{
    auto ctx = cmd->device->ctx.Get();
    ctx->OMSetRenderTargets(0, nullptr, nullptr);
    ID3D11ShaderResourceView* empty[16]{};
    ctx->PSSetShaderResources(0, 16, empty);
    ctx->VSSetShaderResources(0, 16, empty);
    if (cmd->resolveTarget)
    {
        ctx->ResolveSubresource(cmd->resolveTarget.Get(), 0, cmd->resolveSource.Get(), 0, cmd->resolveFormat);
        cmd->resolveTarget.Reset();
        cmd->resolveSource.Reset();
    }
}

API void BindGPUGraphicsPipeline(Command* cmd, SDL_GPUGraphicsPipeline* p)
{
    auto ctx = cmd->device->ctx.Get();
    ctx->IASetPrimitiveTopology(p->topology);
    ctx->VSSetShader(p->vs.Get(), nullptr, 0);
    ctx->PSSetShader(p->ps.Get(), nullptr, 0);
    ctx->RSSetState(p->raster.Get());
    ctx->OMSetBlendState(p->blend.Get(), nullptr, ~0u);
    ctx->OMSetDepthStencilState(p->depth.Get(), 0);
}

static void uniforms(Command* cmd, bool pixel, UINT slot, const void* data, UINT length)
{
    auto d = cmd->device;
    if (slot >= D3D11_COMMONSHADER_CONSTANT_BUFFER_API_SLOT_COUNT || !length || length > 65536)
    {
        cmd->failed = true;
        SDL_SetError("Invalid Direct3D 11 uniform slot or size");
        return;
    }
    auto& buffer = d->uniforms[pixel][slot];
    auto& capacity = d->capacity[pixel][slot];
    if (capacity < length)
    {
        D3D11_BUFFER_DESC desc{};
        desc.ByteWidth = (length + 15u) & ~15u;
        desc.Usage = D3D11_USAGE_DYNAMIC;
        desc.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
        desc.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
        if (!check(d->gpu->CreateBuffer(&desc, nullptr, buffer.ReleaseAndGetAddressOf()), "uniform buffer"))
        {
            capacity = 0;
            cmd->failed = true;
            return;
        }
        capacity = desc.ByteWidth;
    }
    D3D11_MAPPED_SUBRESOURCE mapped{};
    if (!check(d->ctx->Map(buffer.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped), "write uniforms"))
    {
        cmd->failed = true;
        return;
    }
    std::memcpy(mapped.pData, data, length);
    d->ctx->Unmap(buffer.Get(), 0);
    if (pixel) d->ctx->PSSetConstantBuffers(slot, 1, buffer.GetAddressOf());
    else d->ctx->VSSetConstantBuffers(slot, 1, buffer.GetAddressOf());
}

API void PushGPUVertexUniformData(Command* cmd, UINT slot, const void* data, UINT length) { uniforms(cmd, false, slot, data, length); }
API void PushGPUFragmentUniformData(Command* cmd, UINT slot, const void* data, UINT length) { uniforms(cmd, true, slot, data, length); }

static void samplers(Command* cmd, bool pixel, UINT first, const SDL_GPUTextureSamplerBinding* bindings, UINT count)
{
    auto ctx = cmd->device->ctx.Get();
    ID3D11ShaderResourceView* views[16];
    ID3D11SamplerState* states[16];
    if (count > 16 || first > 16 - count)
    {
        cmd->failed = true;
        SDL_SetError("Direct3D 11 supports 16 samplers per stage");
        return;
    }
    for (UINT i = 0; i < count; ++i)
    {
        views[i] = bindings[i].texture->input.Get();
        states[i] = reinterpret_cast<ID3D11SamplerState*>(bindings[i].sampler);
    }
    if (pixel)
    {
        ctx->PSSetShaderResources(first, count, views);
        ctx->PSSetSamplers(first, count, states);
    }
    else
    {
        ctx->VSSetShaderResources(first, count, views);
        ctx->VSSetSamplers(first, count, states);
    }
}

API void BindGPUVertexSamplers(Command* cmd, UINT first, const SDL_GPUTextureSamplerBinding* bindings, UINT count)
{
    samplers(cmd, false, first, bindings, count);
}

API void BindGPUFragmentSamplers(Command* cmd, UINT first, const SDL_GPUTextureSamplerBinding* bindings, UINT count)
{
    samplers(cmd, true, first, bindings, count);
}

API void BindGPUVertexStorageBuffers(Command* cmd, UINT first, SDL_GPUBuffer** buffers, UINT count)
{
    for (UINT i = 0; i < count; ++i)
        cmd->device->ctx->VSSetShaderResources(first + i, 1, buffers[i]->input.GetAddressOf());
}

API void DrawGPUPrimitives(Command* cmd, UINT vertices, UINT instances, UINT first, UINT base)
{
    cmd->device->ctx->DrawInstanced(vertices, instances, first, base);
}

static bool createScalePipeline(Device* d)
{
    static const char source[] = R"(
        Texture2D image : register(t0);
        SamplerState filterState : register(s0);
        float4 vertex(uint i : SV_VertexID, out float2 uv : TEXCOORD0) : SV_Position {
            uv = float2((i << 1) & 2, i & 2);
            return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
        }
        float4 pixel(float4 p : SV_Position, float2 uv : TEXCOORD0) : SV_Target {
            return image.Sample(filterState, uv);
        }
    )";
    ComPtr<ID3DBlob> vs, ps;
    if (!check(D3DCompile(source, sizeof(source)-1, nullptr, nullptr, nullptr, "vertex", "vs_5_0", 0, 0, &vs, nullptr), "blit vertex") ||
        !check(D3DCompile(source, sizeof(source)-1, nullptr, nullptr, nullptr, "pixel", "ps_5_0", 0, 0, &ps, nullptr), "blit pixel")) return false;
    SDL_GPUShader shader;
    if (!check(d->gpu->CreateVertexShader(vs->GetBufferPointer(), vs->GetBufferSize(), nullptr, &shader.vs), "blit vertex shader") ||
        !check(d->gpu->CreatePixelShader(ps->GetBufferPointer(), ps->GetBufferSize(), nullptr, &shader.ps), "blit pixel shader")) return false;
    SDL_GPUColorTargetDescription color{};
    SDL_GPUGraphicsPipelineCreateInfo info{};
    info.vertex_shader = info.fragment_shader = &shader;
    info.target_info.color_target_descriptions = &color;
    info.target_info.num_color_targets = 1;
    std::unique_ptr<SDL_GPUGraphicsPipeline> p(CreateGPUGraphicsPipeline(d, &info));
    if (!p) return false;
    for (int i = 0; i < 2; ++i)
    {
        SDL_GPUSamplerCreateInfo sampler{};
        sampler.address_mode_u = SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE;
        sampler.min_filter = static_cast<SDL_GPUFilter>(i);
        d->filter[i].Attach(CreateGPUSampler(d, &sampler));
        if (!d->filter[i]) return false;
    }
    d->scale = std::move(*p);
    return true;
}

API void BlitGPUTexture(Command* cmd, const SDL_GPUBlitInfo* info)
{
    auto d = cmd->device;
    auto src = info->source.texture;
    auto dst = info->destination.texture;
    if (src->width == dst->width && src->height == dst->height && src->format == dst->format)
    {
        d->ctx->CopyResource(dst->data.Get(), src->data.Get());
        return;
    }
    if (!d->scale.vs && !createScalePipeline(d))
    {
        cmd->failed = true;
        return;
    }
    SDL_GPUColorTargetInfo target{};
    target.texture = dst;
    target.load_op = SDL_GPU_LOADOP_DONT_CARE;
    BeginGPURenderPass(cmd, &target, 1, nullptr);
    BindGPUGraphicsPipeline(cmd, &d->scale);
    d->ctx->PSSetShaderResources(0, 1, src->input.GetAddressOf());
    d->ctx->PSSetSamplers(0, 1, d->filter[info->filter].GetAddressOf());
    d->ctx->Draw(3, 0);
    EndGPURenderPass(cmd);
}

API bool SubmitGPUCommandBuffer(Command* command)
{
    std::unique_ptr<Command> cmd(command);
    auto d = cmd->device;
    if (cmd->failed) return false;
    if (cmd->present && !check(d->swap->Present(d->interval, 0), "present")) return false;
    return check(d->gpu->GetDeviceRemovedReason(), "device status");
}

API ID3D11Query* SubmitGPUCommandBufferAndAcquireFence(Command* cmd)
{
    auto d = cmd->device;
    if (!SubmitGPUCommandBuffer(cmd)) return nullptr;
    D3D11_QUERY_DESC desc{D3D11_QUERY_EVENT, 0};
    ID3D11Query* fence = nullptr;
    if (!check(d->gpu->CreateQuery(&desc, &fence), "fence")) return nullptr;
    d->ctx->End(fence);
    return fence;
}

API bool WaitForGPUFences(Device* d, bool all, ID3D11Query** fences, UINT count)
{
    if (!count) return true;
    bool flushed = false;
    for (;;)
    {
        UINT ready = 0;
        for (UINT i = 0; i < count; ++i)
        {
            HRESULT hr = d->ctx->GetData(fences[i], nullptr, 0, D3D11_ASYNC_GETDATA_DONOTFLUSH);
            if (!check(hr, "wait for fence")) return false;
            if (hr == S_OK) ++ready;
        }
        if (all ? ready == count : ready != 0) return true;
        if (!flushed)
        {
            d->ctx->Flush();
            flushed = true;
        }
        else Sleep(1);
    }
}

API void ReleaseGPUFence(Device*, ID3D11Query* fence) { fence->Release(); }
